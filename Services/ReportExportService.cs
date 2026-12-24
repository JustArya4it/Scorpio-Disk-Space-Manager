using System.IO;
using System.Text;
using System.Text.Json;
using ScorpioDiskSpaceManager.Models;

namespace ScorpioDiskSpaceManager.Services;

public static class ReportExportService
{
    public static void ExportCsv(string filePath, IEnumerable<ExtensionStat> extensions, FileSystemNode root)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Type,NameOrExtension,PathOrDescription,SizeBytes,SizeFormatted,FileCount");

        foreach (var ext in extensions)
        {
            sb.AppendLine($"Extension,\"{Escape(ext.Extension)}\",\"{Escape(ext.Description)}\",{ext.TotalBytes},\"{ext.SizeDisplay}\",{ext.FileCount}");
        }

        var files = new List<FileSystemNode>();
        DuplicateFinderService.CollectFiles(root, files);
        foreach (var f in files.OrderByDescending(x => x.SizeBytes).Take(5000))
        {
            sb.AppendLine($"File,\"{Escape(f.Name)}\",\"{Escape(f.FullPath)}\",{f.SizeBytes},\"{f.SizeDisplay}\",1");
        }

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }

    public static void ExportJson(string filePath, IEnumerable<ExtensionStat> extensions, FileSystemNode root)
    {
        var files = new List<FileSystemNode>();
        DuplicateFinderService.CollectFiles(root, files);

        var report = new
        {
            GeneratedAt = DateTime.Now,
            RootPath = root.FullPath,
            TotalSizeBytes = root.SizeBytes,
            TotalSizeFormatted = root.SizeDisplay,
            TotalFiles = root.FileCount,
            TotalFolders = root.FolderCount,
            Extensions = extensions.Select(e => new
            {
                e.Extension,
                e.Description,
                e.TotalBytes,
                Size = e.SizeDisplay,
                e.FileCount,
                Percentage = Math.Round(e.Percentage, 2)
            }).ToList(),
            LargestFiles = files.OrderByDescending(f => f.SizeBytes).Take(500).Select(f => new
            {
                f.Name,
                f.FullPath,
                f.Extension,
                f.SizeBytes,
                Size = f.SizeDisplay,
                f.LastModified
            }).ToList()
        };

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, Encoding.UTF8);
    }

    private static string Escape(string s) => s.Replace("\"", "\"\"");
}
