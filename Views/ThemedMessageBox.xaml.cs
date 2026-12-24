using System.Windows;

namespace ScorpioDiskSpaceManager.Views;

public partial class ThemedMessageBox : Window
{
    public MessageBoxResult Result { get; private set; } = MessageBoxResult.None;

    private ThemedMessageBox(string message, string title, MessageBoxButton buttons)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;

        if (buttons == MessageBoxButton.YesNo)
        {
            YesOkButton.Content = "Yes";
            NoButton.Content = "No";
            NoButton.Visibility = Visibility.Visible;
        }
        else
        {
            YesOkButton.Content = "OK";
            NoButton.Visibility = Visibility.Collapsed;
        }
    }

    public static MessageBoxResult Show(
        string message,
        string title = "Scorpio Disk Space Manager",
        MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.Information)
    {
        var box = new ThemedMessageBox(message, title, buttons);
        if (System.Windows.Application.Current?.MainWindow is { IsVisible: true } owner)
            box.Owner = owner;
        box.ShowDialog();
        return box.Result;
    }

    private void YesOkButton_Click(object sender, RoutedEventArgs e)
    {
        Result = NoButton.Visibility == Visibility.Visible ? MessageBoxResult.Yes : MessageBoxResult.OK;
        DialogResult = true;
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MessageBoxResult.No;
        DialogResult = false;
    }
}
