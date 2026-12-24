namespace ScorpioDiskSpaceManager.Models;

public class ScanProgress
{
    public string CurrentPath { get; set; } = string.Empty;
    public long FilesScanned { get; set; }
    public long FoldersScanned { get; set; }
    public long BytesFound { get; set; }
    public TimeSpan Elapsed { get; set; }
}
