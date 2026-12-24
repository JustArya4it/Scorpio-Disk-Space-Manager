using System.IO;
using System.Security.Cryptography;
using ScorpioDiskSpaceManager.Models;

namespace ScorpioDiskSpaceManager.Services;

public static class DuplicateFinderService
{
    public static Task<List<DuplicateFileItem>> FindDuplicatesAsync(FileSystemNode rootNode, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var allFiles = new List<FileSystemNode>();
            CollectFiles(rootNode, allFiles);

            // Group by exact file size (> 0) first to avoid unnecessary hashing
            var sizeGroups = allFiles
                .Where(f => f.SizeBytes > 0)
                .GroupBy(f => f.SizeBytes)
                .Where(g => g.Count() > 1);

            var results = new List<DuplicateFileItem>();

            foreach (var sizeGroup in sizeGroups)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var hashGroups = new Dictionary<string, List<FileSystemNode>>(StringComparer.Ordinal);
                foreach (var file in sizeGroup)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string? hash = ComputeSha256(file.FullPath);
                    if (hash == null) continue;

                    if (!hashGroups.TryGetValue(hash, out var list))
                    {
                        list = new List<FileSystemNode>();
                        hashGroups[hash] = list;
                    }
                    list.Add(file);
                }

                foreach (var (hash, files) in hashGroups)
                {
                    if (files.Count < 2) continue;
                    string shortHash = hash[..8];
                    foreach (var f in files)
                    {
                        results.Add(new DuplicateFileItem
                        {
                            GroupKey = shortHash,
                            Name = f.Name,
                            FullPath = f.FullPath,
                            SizeBytes = f.SizeBytes,
                            LastModified = f.LastModified
                        });
                    }
                }
            }

            return results
                .OrderByDescending(d => d.SizeBytes)
                .ThenBy(d => d.GroupKey, StringComparer.Ordinal)
                .ToList();
        }, cancellationToken);
    }

    public static void CollectFiles(FileSystemNode node, List<FileSystemNode> output)
    {
        if (node.IsSpecial) return;
        if (node.Kind == NodeKind.File)
        {
            output.Add(node);
            return;
        }
        foreach (var child in node.Children)
            CollectFiles(child, output);
    }

    private static string? ComputeSha256(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920);
            var hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return null;
        }
    }
}
