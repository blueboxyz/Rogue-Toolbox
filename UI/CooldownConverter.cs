using System.Globalization;
using System.Windows.Data;

namespace RogueToolbox;

/// <summary>Accepts both "2.5" and "2,5". Blank means no cooldown.</summary>
public class CooldownConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double seconds ? seconds.ToString(CultureInfo.InvariantCulture) : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = (value as string ?? "").Trim().Replace(',', '.');
        if (text.Length == 0) return null;
        return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds)
            ? seconds
            : Binding.DoNothing;
    }
}
