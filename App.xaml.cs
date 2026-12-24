using System.Windows;
using Application = System.Windows.Application;

namespace ScorpioDiskSpaceManager;

public partial class App : Application
{
    public static void ApplyTheme(bool dark)
    {
        var dicts = Current.Resources.MergedDictionaries;
        dicts.Clear();
        dicts.Add(new ResourceDictionary
        {
            Source = new Uri(dark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative)
        });
    }
}
