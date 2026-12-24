using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.VisualBasic.FileIO;
using ScorpioDiskSpaceManager.Views;

namespace ScorpioDiskSpaceManager.Services;

public static class FileOperationsService
{
    public static void OpenInExplorer(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else if (Directory.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show($"Could not open Explorer:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static void OpenPowerShellAt(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            string dir = Directory.Exists(path) ? path : (Path.GetDirectoryName(path) ?? path);
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoExit -Command \"Set-Location -LiteralPath '{dir.Replace("'", "''")}'\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show($"Could not open PowerShell:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static void CopyPath(string path)
    {
        if (!string.IsNullOrWhiteSpace(path))
            Clipboard.SetText(path);
    }

    public static bool CanDeleteAll(string path, bool isDirectory, out List<string> blockedItems)
    {
        blockedItems = new List<string>();
        try
        {
            if (isDirectory)
            {
                if (!Directory.Exists(path)) return true;
                foreach (var file in Directory.EnumerateFiles(path, "*", System.IO.SearchOption.AllDirectories))
                {
                    if (!CanAccessForDelete(file))
                        blockedItems.Add(file);
                }
            }
            else
            {
                if (File.Exists(path) && !CanAccessForDelete(path))
                    blockedItems.Add(path);
            }
        }
        catch (Exception ex)
        {
            blockedItems.Add($"{path} ({ex.Message})");
        }
        return blockedItems.Count == 0;
    }

    private static bool CanAccessForDelete(string filePath)
    {
        try
        {
            var attrs = File.GetAttributes(filePath);
            if ((attrs & FileAttributes.ReadOnly) != 0)
                return false;

            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool ShowBlockedWarningIfAny(string path, bool isDirectory)
    {
        if (!CanDeleteAll(path, isDirectory, out var blocked))
        {
            string preview = string.Join("\n", blocked.Take(10));
            if (blocked.Count > 10)
                preview += $"\n...and {blocked.Count - 10} more.";

            ThemedMessageBox.Show(
                $"Cannot delete because {blocked.Count} file(s) are locked, read-only, or inaccessible.\nNothing was deleted.\n\n{preview}",
                "Deletion Cancelled",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    public static bool MoveToRecycleBin(string path, bool isDirectory)
    {
        if (!ShowBlockedWarningIfAny(path, isDirectory))
            return false;

        var confirm = ThemedMessageBox.Show(
            $"All items are accessible and ready to be moved to the Recycle Bin.\n\nDo you want to delete:\n{path}?",
            "Confirm Move to Recycle Bin",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return false;

        try
        {
            if (isDirectory)
                FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            else
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            return true;
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show($"Failed to move to Recycle Bin:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    public static bool DeletePermanently(string path, bool isDirectory)
    {
        if (!ShowBlockedWarningIfAny(path, isDirectory))
            return false;

        var confirm = ThemedMessageBox.Show(
            $"Are you sure you want to PERMANENTLY delete:\n\n{path}\n\nThis action cannot be undone.",
            "Confirm Permanent Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return false;

        try
        {
            if (isDirectory)
                Directory.Delete(path, true);
            else
                File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show($"Failed to delete:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
