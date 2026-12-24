using System.Windows.Media;
using Color = System.Windows.Media.Color;
using ScorpioDiskSpaceManager.Services;

namespace ScorpioDiskSpaceManager.Models;

public class ExtensionStat
{
    public string Extension { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Color Color { get; set; }
    public SolidColorBrush ColorBrush => new(Color);
    public long TotalBytes { get; set; }
    public int FileCount { get; set; }
    public double Percentage { get; set; }

    public string SizeDisplay => SizeFormatter.Format(TotalBytes);
    public string PercentDisplay => $"{Percentage:F1}%";
    public string FileCountDisplay => FileCount.ToString("N0");
}
