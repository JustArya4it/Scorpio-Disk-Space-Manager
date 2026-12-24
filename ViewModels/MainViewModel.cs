using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScorpioDiskSpaceManager.Models;
using ScorpioDiskSpaceManager.Services;
using ScorpioDiskSpaceManager.Views;
using Forms = System.Windows.Forms;

namespace ScorpioDiskSpaceManager.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly DiskScanner _scanner = new();
    private CancellationTokenSource? _scanCts;
    private readonly Stack<FileSystemNode> _navigationHistory = new();
    private readonly Dictionary<string, ScanResult> _cachedScans = new(StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<DriveInfoModel> Drives { get; } = new();
    public ObservableCollection<FileSystemNode> RootTreeItems { get; } = new();
    public ObservableCollection<ExtensionStat> Extensions { get; } = new();
    public ObservableCollection<FileSystemNode> Breadcrumbs { get; } = new();
    public ObservableCollection<DuplicateFileItem> DuplicateFiles { get; } = new();
    public ObservableCollection<FileSystemNode> FilteredFiles { get; } = new();

    public string[] FileFilterOptions { get; } =
    {
        "Files > 100 MB",
        "Files > 500 MB",
        "Files > 1 GB",
        "Older than 1 year",
        "Older than 2 years"
    };

    [ObservableProperty]
    private string _selectedFileFilter = "Files > 100 MB";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isFindingDuplicates;

    [ObservableProperty]
    private string _duplicateStatusText = "Click 'Find Duplicates' to scan by size + SHA-256 hash.";

    [ObservableProperty]
    private bool _isShowingOverview = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeButtonContent))]
    private bool _isDarkTheme = true;

    public string ThemeButtonContent => IsDarkTheme ? "💡 Light" : "🌙 Dark";

    [ObservableProperty]
    private bool _showFreeAndUnknown = true;

    public bool IsBusy => IsScanning || IsFindingDuplicates;
    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    private FileSystemNode? _currentRoot;

    [ObservableProperty]
    private FileSystemNode? _selectedNode;

    [ObservableProperty]
    private ExtensionStat? _selectedExtension;

    [ObservableProperty]
    private string? _highlightedExtension;

    [ObservableProperty]
    private long _driveFreeBytes;

    [ObservableProperty]
    private long _unknownBytes;

    [ObservableProperty]
    private string _statusMessage = "Select a drive or folder to analyze disk space.";

    [ObservableProperty]
    private string _scanPathText = string.Empty;

    [ObservableProperty]
    private string _scanStatsText = string.Empty;

    public bool CanGoBack => _navigationHistory.Count > 0;

    public MainViewModel()
    {
        LoadDrives();
    }

    [RelayCommand]
    public void LoadDrives()
    {
        Drives.Clear();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady) continue;
                Drives.Add(new DriveInfoModel
                {
                    Name = drive.Name,
                    Label = drive.VolumeLabel,
                    FileSystem = drive.DriveFormat,
                    DriveTypeText = drive.DriveType.ToString(),
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace
                });
            }
            catch
            {
                // Skip inaccessible drives
            }
        }
    }

    [RelayCommand]
    public void ShowOverview()
    {
        IsShowingOverview = true;
        LoadDrives();
    }

    [RelayCommand]
    public async Task ScanSelectedDrivesAsync()
    {
        var selected = Drives.Where(d => d.IsSelected).ToList();
        if (selected.Count == 0)
        {
            ThemedMessageBox.Show("Please check at least one drive to scan, or click a drive's Scan button.",
                "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await StartScanAsync(selected[0].Name);
    }

    [RelayCommand]
    public async Task ScanDriveAsync(DriveInfoModel? drive)
    {
        if (drive == null) return;
        await StartScanAsync(drive.Name);
    }

    [RelayCommand]
    public async Task OpenOrScanDriveAsync(DriveInfoModel? drive)
    {
        if (drive == null) return;
        if (_cachedScans.TryGetValue(drive.Name, out var cached))
        {
            ApplyScanResult(cached);
            IsShowingOverview = false;
            StatusMessage = $"Loaded cached scan for {drive.Name} ({SizeFormatter.Format(cached.RootNode.SizeBytes)}) — click Scan Drive to rescan.";
            ScanStatsText = $"{cached.TotalFilesScanned:N0} files  |  {cached.TotalFoldersScanned:N0} folders  |  {SizeFormatter.Format(cached.RootNode.SizeBytes)}";
            return;
        }
        await StartScanAsync(drive.Name);
    }

    private void ApplyScanResult(ScanResult result)
    {
        HighlightedExtension = null;
        SelectedExtension = null;
        _navigationHistory.Clear();
        OnPropertyChanged(nameof(CanGoBack));

        result.RootNode.IsExpanded = true;
        CurrentRoot = result.RootNode;
        DriveFreeBytes = result.DriveFreeBytes;
        UnknownBytes = result.UnknownBytes;

        RootTreeItems.Clear();
        RootTreeItems.Add(result.RootNode);

        Extensions.Clear();
        foreach (var ext in result.ExtensionStats)
            Extensions.Add(ext);

        UpdateBreadcrumbs(result.RootNode);
    }

    [RelayCommand]
    public async Task BrowseAndScanFolderAsync()
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "Select a folder to analyze",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            await StartScanAsync(dialog.SelectedPath);
        }
    }

    [RelayCommand]
    public void CancelScan()
    {
        _scanCts?.Cancel();
        StatusMessage = "Cancelling scan...";
    }

    private async Task StartScanAsync(string path)
    {
        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();

        IsShowingOverview = false;
        IsScanning = true;

        // Reset previous state and results before starting the new scan
        CurrentRoot = null;
        SelectedNode = null;
        HighlightedExtension = null;
        SelectedExtension = null;
        DriveFreeBytes = 0;
        UnknownBytes = 0;
        RootTreeItems.Clear();
        Extensions.Clear();
        Breadcrumbs.Clear();
        DuplicateFiles.Clear();
        FilteredFiles.Clear();
        DuplicateStatusText = "Click 'Find Duplicates' to scan by size + SHA-256 hash.";
        _navigationHistory.Clear();
        OnPropertyChanged(nameof(CanGoBack));
        StatusMessage = $"Scanning {path}...";
        ScanPathText = path;
        ScanStatsText = "Starting...";

        var progress = new Progress<ScanProgress>(p =>
        {
            ScanPathText = p.CurrentPath;
            StatusMessage = $"Scanning: {p.CurrentPath}";
            ScanStatsText = $"{p.FilesScanned:N0} files  |  {p.FoldersScanned:N0} folders  |  {SizeFormatter.Format(p.BytesFound)}  |  {p.Elapsed:mm\\:ss}";
        });

        try
        {
            var result = await _scanner.ScanAsync(path, progress, _scanCts.Token);

            _cachedScans[path] = result;
            ApplyScanResult(result);

            StatusMessage = $"Scanned {result.TotalFilesScanned:N0} files in {result.TotalFoldersScanned:N0} folders ({SizeFormatter.Format(result.RootNode.SizeBytes)}) in {result.Elapsed.TotalSeconds:F1}s";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Scan error: {ex.Message}";
            ThemedMessageBox.Show($"Error scanning path:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsScanning = false;
        }
    }

    partial void OnSelectedExtensionChanged(ExtensionStat? value)
    {
        HighlightedExtension = value?.Extension;
    }

    [RelayCommand]
    public void ClearExtensionFilter()
    {
        SelectedExtension = null;
        HighlightedExtension = null;
    }

    [RelayCommand]
    public void DrillIntoNode(FileSystemNode? node)
    {
        if (node == null || !node.IsDirectory || CurrentRoot == null || ReferenceEquals(node, CurrentRoot))
            return;

        _navigationHistory.Push(CurrentRoot);
        OnPropertyChanged(nameof(CanGoBack));
        node.IsExpanded = true;
        CurrentRoot = node;
        RootTreeItems.Clear();
        RootTreeItems.Add(node);
        UpdateBreadcrumbs(node);
    }

    [RelayCommand]
    public void GoBack()
    {
        if (_navigationHistory.Count == 0) return;
        var prev = _navigationHistory.Pop();
        OnPropertyChanged(nameof(CanGoBack));
        CurrentRoot = prev;
        RootTreeItems.Clear();
        RootTreeItems.Add(prev);
        UpdateBreadcrumbs(prev);
    }

    private void UpdateBreadcrumbs(FileSystemNode node)
    {
        Breadcrumbs.Clear();
        var stack = new Stack<FileSystemNode>();
        FileSystemNode? cur = node;
        while (cur != null)
        {
            stack.Push(cur);
            cur = cur.Parent;
        }
        foreach (var item in stack)
            Breadcrumbs.Add(item);
    }

    public void SelectAndExpandNode(FileSystemNode node)
    {
        FileSystemNode? cur = node.Parent;
        while (cur != null)
        {
            cur.IsExpanded = true;
            cur = cur.Parent;
        }
        node.IsSelected = true;
        SelectedNode = node;
    }

    [RelayCommand]
    public void OpenInExplorer(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        FileOperationsService.OpenInExplorer(target.FullPath);
    }

    [RelayCommand]
    public void OpenPowerShell(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        FileOperationsService.OpenPowerShellAt(target.FullPath);
    }

    [RelayCommand]
    public void CopyPath(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        FileOperationsService.CopyPath(target.FullPath);
        StatusMessage = $"Copied path: {target.FullPath}";
    }

    [RelayCommand]
    public async Task MoveToRecycleBinAsync(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        string? rescanPath = GetParentRescanPath(target);
        if (FileOperationsService.MoveToRecycleBin(target.FullPath, target.IsDirectory))
        {
            target.Parent?.Children.Remove(target);
            StatusMessage = $"Moved to Recycle Bin: {target.Name}";
            if (!string.IsNullOrEmpty(rescanPath))
                await StartScanAsync(rescanPath);
        }
    }

    [RelayCommand]
    public async Task DeletePermanentlyAsync(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        string? rescanPath = GetParentRescanPath(target);
        if (FileOperationsService.DeletePermanently(target.FullPath, target.IsDirectory))
        {
            target.Parent?.Children.Remove(target);
            StatusMessage = $"Permanently deleted: {target.Name}";
            if (!string.IsNullOrEmpty(rescanPath))
                await StartScanAsync(rescanPath);
        }
    }

    private string? GetParentRescanPath(FileSystemNode target)
    {
        // File deleted -> rescan its containing folder
        // Folder deleted -> go up to its parent folder and rescan it
        if (target.Parent != null && !target.Parent.IsSpecial && Directory.Exists(target.Parent.FullPath))
            return target.Parent.FullPath;

        string? parentDir = Path.GetDirectoryName(target.FullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
            return parentDir;

        return CurrentRoot?.FullPath;
    }

    [RelayCommand]
    public async Task RescanNodeAsync(FileSystemNode? node)
    {
        var target = node ?? SelectedNode ?? CurrentRoot;
        if (target == null || target.IsSpecial) return;
        string path = target.IsDirectory ? target.FullPath : (Path.GetDirectoryName(target.FullPath) ?? target.FullPath);
        await StartScanAsync(path);
    }

    [RelayCommand]
    public void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
        App.ApplyTheme(IsDarkTheme);
    }

    [RelayCommand]
    public async Task FindDuplicatesAsync()
    {
        if (CurrentRoot == null || IsFindingDuplicates) return;
        IsFindingDuplicates = true;
        DuplicateFiles.Clear();
        DuplicateStatusText = "Scanning for duplicate files (SHA-256)...";

        try
        {
            var cts = _scanCts ?? new CancellationTokenSource();
            var dupes = await DuplicateFinderService.FindDuplicatesAsync(CurrentRoot, cts.Token);
            foreach (var d in dupes)
                DuplicateFiles.Add(d);

            DuplicateStatusText = dupes.Count == 0
                ? "No duplicate files found."
                : $"Found {dupes.Count:N0} duplicate file entries.";
        }
        catch (OperationCanceledException)
        {
            DuplicateStatusText = "Duplicate scan cancelled.";
        }
        catch (Exception ex)
        {
            DuplicateStatusText = $"Error: {ex.Message}";
        }
        finally
        {
            IsFindingDuplicates = false;
        }
    }

    [RelayCommand]
    public void ApplyFileFilter()
    {
        FilteredFiles.Clear();
        if (CurrentRoot == null) return;

        var allFiles = new List<FileSystemNode>();
        DuplicateFinderService.CollectFiles(CurrentRoot, allFiles);

        IEnumerable<FileSystemNode> query = SelectedFileFilter switch
        {
            "Files > 500 MB" => allFiles.Where(f => f.SizeBytes >= 500L * 1024 * 1024),
            "Files > 1 GB" => allFiles.Where(f => f.SizeBytes >= 1024L * 1024 * 1024),
            "Older than 1 year" => allFiles.Where(f => f.LastModified != DateTime.MinValue && f.LastModified < DateTime.Now.AddYears(-1)),
            "Older than 2 years" => allFiles.Where(f => f.LastModified != DateTime.MinValue && f.LastModified < DateTime.Now.AddYears(-2)),
            _ => allFiles.Where(f => f.SizeBytes >= 100L * 1024 * 1024)
        };

        foreach (var file in query.OrderByDescending(f => f.SizeBytes).Take(2000))
            FilteredFiles.Add(file);

        StatusMessage = $"Filter '{SelectedFileFilter}' matched {FilteredFiles.Count:N0} file(s).";
    }

    [RelayCommand]
    public void ExportCsv()
    {
        if (CurrentRoot == null)
        {
            ThemedMessageBox.Show("Please scan a drive or folder first.", "Export Report", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Scan Report (CSV)",
            Filter = "CSV File (*.csv)|*.csv",
            FileName = $"ScorpioDiskReport_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };
        if (dlg.ShowDialog() == true)
        {
            ReportExportService.ExportCsv(dlg.FileName, Extensions, CurrentRoot);
            StatusMessage = $"Exported CSV report to {dlg.FileName}";
        }
    }

    [RelayCommand]
    public void ExportJson()
    {
        if (CurrentRoot == null)
        {
            ThemedMessageBox.Show("Please scan a drive or folder first.", "Export Report", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Scan Report (JSON)",
            Filter = "JSON File (*.json)|*.json",
            FileName = $"ScorpioDiskReport_{DateTime.Now:yyyyMMdd_HHmm}.json"
        };
        if (dlg.ShowDialog() == true)
        {
            ReportExportService.ExportJson(dlg.FileName, Extensions, CurrentRoot);
            StatusMessage = $"Exported JSON report to {dlg.FileName}";
        }
    }
}
