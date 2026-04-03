using System.Windows;
using Crawler.Models;

namespace Crawler.Services;

public sealed class ThemeService : IThemeService
{
    private const string LightSource = "Themes/Light.xaml";
    private const string DarkSource = "Themes/Dark.xaml";
    private readonly object _sync = new();

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

    public void ApplyTheme(AppTheme theme)
    {
        if (Application.Current is null)
        {
            return;
        }

        lock (_sync)
        {
            var merged = Application.Current.Resources.MergedDictionaries;
            var currentThemeDictionary = merged.FirstOrDefault(dictionary =>
                dictionary.Source is not null &&
                (dictionary.Source.OriginalString.EndsWith("Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                 dictionary.Source.OriginalString.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase)));

            if (currentThemeDictionary is not null)
            {
                merged.Remove(currentThemeDictionary);
            }

            var source = theme == AppTheme.Dark ? DarkSource : LightSource;
            merged.Insert(0, new ResourceDictionary { Source = new Uri(source, UriKind.Relative) });
            CurrentTheme = theme;
        }
    }
}
