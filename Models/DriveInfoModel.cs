using CommunityToolkit.Mvvm.ComponentModel;
using ScorpioDiskSpaceManager.Services;

namespace ScorpioDiskSpaceManager.Models;

public partial class DriveInfoModel : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string FileSystem { get; set; } = string.Empty;
    public string DriveTypeText { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public long FreeBytes { get; set; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsedPercentage => TotalBytes > 0 ? (double)UsedBytes / TotalBytes * 100.0 : 0.0;

    public string DisplayName => string.IsNullOrWhiteSpace(Label)
        ? $"{Name} ({DriveTypeText})"
        : $"{Label} ({Name})";

    public string TotalDisplay => SizeFormatter.Format(TotalBytes);
    public string UsedDisplay => SizeFormatter.Format(UsedBytes);
    public string FreeDisplay => SizeFormatter.Format(FreeBytes);
    public string UsedPercentDisplay => $"{UsedPercentage:F1}%";

    [ObservableProperty]
    private bool _isSelected;
}
