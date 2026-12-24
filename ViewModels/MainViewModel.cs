using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScorpioDiskSpaceManager.Models;
using ScorpioDiskSpaceManager.Services;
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

    [ObservableProperty]
    private bool _isShowingOverview = true;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isDarkTheme = true;

    [ObservableProperty]
    private bool _showFreeAndUnknown = true;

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
            MessageBox.Show("Please check at least one drive to scan, or click a drive's Scan button.",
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
        _navigationHistory.Clear();
        OnPropertyChanged(nameof(CanGoBack));
        StatusMessage = $"Scanning {path}...";
        ScanPathText = path;
        ScanStatsText = "Starting...";

        var progress = new Progress<ScanProgress>(p =>
        {
            ScanPathText = p.CurrentPath;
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
            MessageBox.Show($"Error scanning path:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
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
        if (FileOperationsService.MoveToRecycleBin(target.FullPath, target.IsDirectory))
        {
            target.Parent?.Children.Remove(target);
            StatusMessage = $"Moved to Recycle Bin: {target.Name}";
            if (CurrentRoot != null)
                await StartScanAsync(CurrentRoot.FullPath);
        }
    }

    [RelayCommand]
    public async Task DeletePermanentlyAsync(FileSystemNode? node)
    {
        var target = node ?? SelectedNode;
        if (target == null || target.IsSpecial) return;
        if (FileOperationsService.DeletePermanently(target.FullPath, target.IsDirectory))
        {
            target.Parent?.Children.Remove(target);
            StatusMessage = $"Permanently deleted: {target.Name}";
            if (CurrentRoot != null)
                await StartScanAsync(CurrentRoot.FullPath);
        }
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
}
