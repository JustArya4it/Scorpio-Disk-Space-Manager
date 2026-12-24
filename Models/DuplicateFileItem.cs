using ScorpioDiskSpaceManager.Services;

namespace ScorpioDiskSpaceManager.Models;

public class DuplicateFileItem
{
    public string GroupKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastModified { get; set; }

    public string SizeDisplay => SizeFormatter.Format(SizeBytes);
    public string LastModifiedDisplay => LastModified == DateTime.MinValue ? "—" : LastModified.ToString("yyyy-MM-dd HH:mm");
}
