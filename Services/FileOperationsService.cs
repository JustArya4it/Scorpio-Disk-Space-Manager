using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.VisualBasic.FileIO;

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
            MessageBox.Show($"Could not open Explorer:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            MessageBox.Show($"Could not open PowerShell:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static void CopyPath(string path)
    {
        if (!string.IsNullOrWhiteSpace(path))
            Clipboard.SetText(path);
    }

    public static bool MoveToRecycleBin(string path, bool isDirectory)
    {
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
            MessageBox.Show($"Failed to move to Recycle Bin:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    public static bool DeletePermanently(string path, bool isDirectory)
    {
        var confirm = MessageBox.Show(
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
            MessageBox.Show($"Failed to delete:\n{ex.Message}", "Scorpio Disk Space Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
