using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace QingTie.Converters;

public sealed class HexToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Fallback = CreateFrozen("#F26A4B");

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string hex)
        {
            try
            {
                return CreateFrozen(hex);
            }
            catch
            {
                // Fall through to the brand accent.
            }
        }

        return Fallback;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush CreateFrozen(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
