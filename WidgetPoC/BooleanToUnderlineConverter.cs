using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WidgetPoC
{
    public class BooleanToUnderlineConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is bool isHomeTeam)
            {
                if (isHomeTeam)
                {
                    return TextDecorations.Underline;
                }
                else
                {
                    return null;
                }
            }
            else
            {
                return null;
            }
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
