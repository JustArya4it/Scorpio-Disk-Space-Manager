using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ScorpioDiskSpaceManager.Services;

namespace ScorpioDiskSpaceManager.Models;

public enum NodeKind
{
    Directory,
    File,
    FreeSpace,
    UnknownSpace
}

public partial class FileSystemNode : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public NodeKind Kind { get; set; } = NodeKind.File;
    public bool IsDirectory => Kind == NodeKind.Directory;
    public bool IsSpecial => Kind == NodeKind.FreeSpace || Kind == NodeKind.UnknownSpace;

    public long SizeBytes { get; set; }
    public int FileCount { get; set; }
    public int FolderCount { get; set; }
    public DateTime LastModified { get; set; }
    public double PercentageOfParent { get; set; }
    public double PercentageOfRoot { get; set; }

    public FileSystemNode? Parent { get; set; }
    public ObservableCollection<FileSystemNode> Children { get; set; } = new();

    public string SizeDisplay => SizeFormatter.Format(SizeBytes);
    public string PercentOfParentDisplay => $"{PercentageOfParent:F1}%";
    public string PercentOfRootDisplay => $"{PercentageOfRoot:F1}%";
    public string LastModifiedDisplay => IsSpecial ? "—" : (LastModified == DateTime.MinValue ? "—" : LastModified.ToString("yyyy-MM-dd HH:mm"));
    public string FileCountDisplay => IsDirectory ? FileCount.ToString("N0") : (IsSpecial ? "—" : "1");
    public string FolderCountDisplay => IsDirectory ? FolderCount.ToString("N0") : "—";

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    public void RecalculatePercentages(long rootTotalBytes)
    {
        if (Parent != null && Parent.SizeBytes > 0)
            PercentageOfParent = Math.Clamp((double)SizeBytes / Parent.SizeBytes * 100.0, 0.0, 100.0);
        else
            PercentageOfParent = 100.0;

        PercentageOfRoot = rootTotalBytes > 0
            ? Math.Clamp((double)SizeBytes / rootTotalBytes * 100.0, 0.0, 100.0)
            : 0.0;
    }

    public void SortChildrenDescending()
    {
        if (Children.Count <= 1) return;
        var sorted = Children.OrderByDescending(c => c.SizeBytes).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        Children.Clear();
        foreach (var child in sorted)
            Children.Add(child);
    }
}
