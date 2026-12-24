using System.Windows;
using System.Windows.Input;
using ScorpioDiskSpaceManager.Models;
using ScorpioDiskSpaceManager.ViewModels;

namespace ScorpioDiskSpaceManager.Views;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext;

    public MainWindow()
    {
        InitializeComponent();

        Treemap.NodeClicked += node => ViewModel.SelectAndExpandNode(node);
        Treemap.NodeDoubleClicked += node => ViewModel.DrillIntoNode(node);
    }

    private void DirectoryTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is FileSystemNode node)
        {
            ViewModel.SelectedNode = node;
            Treemap.SelectedNode = node;
        }
    }

    private void DirectoryTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.SelectedNode is { IsDirectory: true } node)
        {
            ViewModel.DrillIntoNode(node);
        }
    }

    private void MenuOpenExplorer_Click(object sender, RoutedEventArgs e) =>
        ViewModel.OpenInExplorer(ViewModel.SelectedNode);

    private void MenuOpenPowerShell_Click(object sender, RoutedEventArgs e) =>
        ViewModel.OpenPowerShell(ViewModel.SelectedNode);

    private void MenuCopyPath_Click(object sender, RoutedEventArgs e) =>
        ViewModel.CopyPath(ViewModel.SelectedNode);

    private async void MenuRescan_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.RescanNodeAsync(ViewModel.SelectedNode);

    private async void MenuRecycleBin_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.MoveToRecycleBinAsync(ViewModel.SelectedNode);

    private async void MenuDeletePermanent_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.DeletePermanentlyAsync(ViewModel.SelectedNode);

    private async void DriveCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement fe && fe.DataContext is DriveInfoModel drive)
        {
            await ViewModel.OpenOrScanDriveAsync(drive);
        }
    }

    private void TreeViewItem_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        // Prevent the TreeView from auto-scrolling horizontally when selecting or double-clicking items
        e.Handled = true;
    }
}
