using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Client.Models;

namespace Client.Converters;

public class CellStateToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not CellState state) return Brushes.LightGray;

        bool isOwn = parameter?.ToString() == "own";

        return state switch
        {
            CellState.Empty => isOwn ? Brushes.LightSteelBlue : new SolidColorBrush(Color.FromRgb(200, 220, 240)),
            CellState.Ship => isOwn ? new SolidColorBrush(Color.FromRgb(55, 71, 79)) : new SolidColorBrush(Color.FromRgb(200, 220, 240)),
            CellState.Hit => new SolidColorBrush(Color.FromRgb(198, 40, 40)),
            CellState.Miss => new SolidColorBrush(Color.FromRgb(144, 164, 174)),
            _ => Brushes.LightGray
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
