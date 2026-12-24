using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace ScorpioDiskSpaceManager.Services;

public static class ExtensionColorPalette
{
    private static readonly Dictionary<string, (Color Color, string Description)> Known =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".mp4"] = (Color.FromRgb(239, 68, 68), "Video File (MP4)"),
            [".mkv"] = (Color.FromRgb(220, 38, 38), "Video File (MKV)"),
            [".avi"] = (Color.FromRgb(248, 113, 113), "Video File (AVI)"),
            [".mov"] = (Color.FromRgb(185, 28, 28), "Video File (MOV)"),
            [".mp3"] = (Color.FromRgb(249, 115, 22), "Audio File (MP3)"),
            [".wav"] = (Color.FromRgb(234, 88, 12), "Audio File (WAV)"),
            [".flac"] = (Color.FromRgb(251, 146, 60), "Audio File (FLAC)"),
            [".jpg"] = (Color.FromRgb(16, 185, 129), "JPEG Image"),
            [".jpeg"] = (Color.FromRgb(16, 185, 129), "JPEG Image"),
            [".png"] = (Color.FromRgb(5, 150, 105), "PNG Image"),
            [".gif"] = (Color.FromRgb(52, 211, 153), "GIF Image"),
            [".webp"] = (Color.FromRgb(20, 184, 166), "WebP Image"),
            [".zip"] = (Color.FromRgb(234, 179, 8), "ZIP Archive"),
            [".rar"] = (Color.FromRgb(202, 138, 4), "RAR Archive"),
            [".7z"] = (Color.FromRgb(161, 98, 7), "7-Zip Archive"),
            [".iso"] = (Color.FromRgb(168, 85, 247), "Disk Image (ISO)"),
            [".exe"] = (Color.FromRgb(59, 130, 246), "Executable Application"),
            [".dll"] = (Color.FromRgb(96, 165, 250), "Dynamic Link Library"),
            [".sys"] = (Color.FromRgb(37, 99, 235), "System File"),
            [".pdf"] = (Color.FromRgb(244, 63, 94), "PDF Document"),
            [".docx"] = (Color.FromRgb(14, 165, 233), "Word Document"),
            [".xlsx"] = (Color.FromRgb(34, 197, 94), "Excel Spreadsheet"),
            [".pptx"] = (Color.FromRgb(249, 115, 22), "PowerPoint Presentation"),
            [".txt"] = (Color.FromRgb(148, 163, 184), "Text File"),
            [".log"] = (Color.FromRgb(100, 116, 139), "Log File"),
            [".json"] = (Color.FromRgb(250, 204, 21), "JSON Data File"),
            [".xml"] = (Color.FromRgb(192, 132, 252), "XML Data File"),
            [".cs"] = (Color.FromRgb(139, 92, 246), "C# Source File"),
            [".js"] = (Color.FromRgb(234, 179, 8), "JavaScript File"),
            [".py"] = (Color.FromRgb(56, 189, 248), "Python Source File"),
            [".db"] = (Color.FromRgb(236, 72, 153), "Database File"),
            [".bak"] = (Color.FromRgb(120, 113, 108), "Backup File"),
        };

    private static readonly Color[] FallbackPalette =
    {
        Color.FromRgb(99, 102, 241),
        Color.FromRgb(14, 165, 233),
        Color.FromRgb(20, 184, 166),
        Color.FromRgb(132, 204, 22),
        Color.FromRgb(245, 158, 11),
        Color.FromRgb(236, 72, 153),
        Color.FromRgb(168, 85, 247),
        Color.FromRgb(100, 116, 139),
    };

    public static Color GetColor(string extension)
    {
        if (string.IsNullOrEmpty(extension))
            return Color.FromRgb(148, 163, 184);

        if (Known.TryGetValue(extension, out var info))
            return info.Color;

        int hash = Math.Abs(extension.ToLowerInvariant().GetHashCode());
        return FallbackPalette[hash % FallbackPalette.Length];
    }

    public static string GetDescription(string extension)
    {
        if (string.IsNullOrEmpty(extension))
            return "Files (No Extension)";

        if (Known.TryGetValue(extension, out var info))
            return info.Description;

        return $"{extension.TrimStart('.').ToUpperInvariant()} File";
    }
}
