using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using ScorpioDiskSpaceManager.Models;

namespace ScorpioDiskSpaceManager.Services;

public class ScanResult
{
    public FileSystemNode RootNode { get; set; } = new();
    public List<ExtensionStat> ExtensionStats { get; set; } = new();
    public long DriveTotalBytes { get; set; }
    public long DriveFreeBytes { get; set; }
    public long UnknownBytes { get; set; }
    public long TotalFilesScanned { get; set; }
    public long TotalFoldersScanned { get; set; }
    public TimeSpan Elapsed { get; set; }
}

public class DiskScanner
{
    public Task<ScanResult> ScanAsync(
        string rootPath,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            long filesScanned = 0;
            long foldersScanned = 0;
            long bytesFound = 0;
            long lastReportTicks = 0;

            var extTotals = new ConcurrentDictionary<string, (long Bytes, int Count)>(StringComparer.OrdinalIgnoreCase);

            void MaybeReport(string path)
            {
                if (progress == null) return;
                long now = sw.ElapsedMilliseconds;
                long prev = Interlocked.Read(ref lastReportTicks);
                if (now - prev >= 120 && Interlocked.CompareExchange(ref lastReportTicks, now, prev) == prev)
                {
                    progress.Report(new ScanProgress
                    {
                        CurrentPath = path,
                        FilesScanned = Interlocked.Read(ref filesScanned),
                        FoldersScanned = Interlocked.Read(ref foldersScanned),
                        BytesFound = Interlocked.Read(ref bytesFound),
                        Elapsed = sw.Elapsed
                    });
                }
            }

            FileSystemNode ScanDirectory(string path, FileSystemNode? parent, int depth)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var dirInfo = new DirectoryInfo(path);
                var node = new FileSystemNode
                {
                    Name = string.IsNullOrEmpty(dirInfo.Name) ? path : dirInfo.Name,
                    FullPath = dirInfo.FullName,
                    Kind = NodeKind.Directory,
                    Parent = parent,
                    LastModified = SafeGetLastWriteTime(dirInfo)
                };

                Interlocked.Increment(ref foldersScanned);
                MaybeReport(path);

                // Avoid infinite loops from symlinks, junctions, and reparse points
                if (parent != null && IsReparsePoint(dirInfo))
                    return node;

                List<FileSystemNode> children = new();
                long totalSize = 0;
                int fileCount = 0;
                int folderCount = 0;

                // Enumerate files
                try
                {
                    foreach (var file in dirInfo.EnumerateFiles())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            long len = file.Length;
                            string ext = string.IsNullOrEmpty(file.Extension) ? "(no ext)" : file.Extension.ToLowerInvariant();
                            var fileNode = new FileSystemNode
                            {
                                Name = file.Name,
                                FullPath = file.FullName,
                                Extension = ext,
                                Kind = NodeKind.File,
                                SizeBytes = len,
                                FileCount = 1,
                                FolderCount = 0,
                                LastModified = file.LastWriteTime,
                                Parent = node
                            };
                            children.Add(fileNode);
                            totalSize += len;
                            fileCount++;

                            Interlocked.Increment(ref filesScanned);
                            Interlocked.Add(ref bytesFound, len);
                            extTotals.AddOrUpdate(ext, (len, 1), (_, old) => (old.Bytes + len, old.Count + 1));
                        }
                        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PathTooLongException)
                        {
                            // Skip inaccessible file
                        }
                    }
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PathTooLongException)
                {
                    // Skip unauthorized folder listing
                }

                // Enumerate subdirectories
                List<string> subDirs = new();
                try
                {
                    foreach (var sub in dirInfo.EnumerateDirectories())
                    {
                        if (!IsReparsePoint(sub))
                            subDirs.Add(sub.FullName);
                    }
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PathTooLongException)
                {
                    // Skip unauthorized subdirectory listing
                }

                if (depth <= 1 && subDirs.Count > 1)
                {
                    var parallelResults = new ConcurrentBag<FileSystemNode>();
                    Parallel.ForEach(subDirs, new ParallelOptions { CancellationToken = cancellationToken }, subPath =>
                    {
                        var childNode = ScanDirectory(subPath, node, depth + 1);
                        parallelResults.Add(childNode);
                    });
                    foreach (var childNode in parallelResults)
                    {
                        children.Add(childNode);
                        totalSize += childNode.SizeBytes;
                        fileCount += childNode.FileCount;
                        folderCount += 1 + childNode.FolderCount;
                    }
                }
                else
                {
                    foreach (var subPath in subDirs)
                    {
                        var childNode = ScanDirectory(subPath, node, depth + 1);
                        children.Add(childNode);
                        totalSize += childNode.SizeBytes;
                        fileCount += childNode.FileCount;
                        folderCount += 1 + childNode.FolderCount;
                    }
                }

                node.SizeBytes = totalSize;
                node.FileCount = fileCount;
                node.FolderCount = folderCount;

                // Sort descending by size
                foreach (var child in children.OrderByDescending(c => c.SizeBytes).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
                {
                    node.Children.Add(child);
                }

                return node;
            }

            var rootNode = ScanDirectory(rootPath, null, 0);
            sw.Stop();

            long driveTotal = 0;
            long driveFree = 0;
            long unknownBytes = 0;
            try
            {
                var driveRoot = Path.GetPathRoot(rootPath);
                if (!string.IsNullOrEmpty(driveRoot) &&
                    string.Equals(Path.GetFullPath(rootPath).TrimEnd('\\'), driveRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    var dInfo = new DriveInfo(driveRoot);
                    if (dInfo.IsReady)
                    {
                        driveTotal = dInfo.TotalSize;
                        driveFree = dInfo.AvailableFreeSpace;
                        long driveUsed = Math.Max(0, driveTotal - driveFree);
                        unknownBytes = Math.Max(0, driveUsed - rootNode.SizeBytes);
                    }
                }
            }
            catch
            {
                // Non-drive path or unavailable metadata
            }

            // Recalculate percentages
            long denom = driveTotal > 0 ? driveTotal : Math.Max(1, rootNode.SizeBytes);
            void UpdatePercents(FileSystemNode current)
            {
                current.RecalculatePercentages(denom);
                foreach (var child in current.Children)
                    UpdatePercents(child);
            }
            UpdatePercents(rootNode);

            // Build extension stats
            long totalFileBytes = Math.Max(1, rootNode.SizeBytes);
            var extStats = extTotals
                .OrderByDescending(kv => kv.Value.Bytes)
                .Select(kv => new ExtensionStat
                {
                    Extension = kv.Key,
                    Description = ExtensionColorPalette.GetDescription(kv.Key == "(no ext)" ? "" : kv.Key),
                    Color = ExtensionColorPalette.GetColor(kv.Key == "(no ext)" ? "" : kv.Key),
                    TotalBytes = kv.Value.Bytes,
                    FileCount = kv.Value.Count,
                    Percentage = (double)kv.Value.Bytes / totalFileBytes * 100.0
                })
                .ToList();

            progress?.Report(new ScanProgress
            {
                CurrentPath = "Scan complete",
                FilesScanned = filesScanned,
                FoldersScanned = foldersScanned,
                BytesFound = bytesFound,
                Elapsed = sw.Elapsed
            });

            return new ScanResult
            {
                RootNode = rootNode,
                ExtensionStats = extStats,
                DriveTotalBytes = driveTotal,
                DriveFreeBytes = driveFree,
                UnknownBytes = unknownBytes,
                TotalFilesScanned = filesScanned,
                TotalFoldersScanned = foldersScanned,
                Elapsed = sw.Elapsed
            };
        }, cancellationToken);
    }

    private static bool IsReparsePoint(FileSystemInfo info)
    {
        try
        {
            return (info.Attributes & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return true;
        }
    }

    private static DateTime SafeGetLastWriteTime(FileSystemInfo info)
    {
        try { return info.LastWriteTime; }
        catch { return DateTime.MinValue; }
    }
}
