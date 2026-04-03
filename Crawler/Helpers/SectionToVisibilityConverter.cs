using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Crawler.Models;

namespace Crawler.Helpers;

public sealed class SectionToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ShellSection current || parameter is null)
        {
            return Visibility.Collapsed;
        }

        return string.Equals(current.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
