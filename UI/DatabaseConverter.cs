using System.Globalization;
using System.Windows.Data;

namespace RogueToolbox;

/// <summary>Move name to what the database says about its cooldown.</summary>
public class DatabaseConverter(MoveDatabase database) : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string name && name.Length > 0 ? database.Find(name)?.Describe() ?? "not listed" : "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
