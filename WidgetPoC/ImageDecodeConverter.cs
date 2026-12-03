using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace WidgetPoC
{
    public class ImageDecodeConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value == null)
            {
                return null;
            }

            if (string.IsNullOrEmpty(value.ToString()))
            {
                return null;
            }

            int decodeSize = 20;
            if (parameter != null && int.TryParse(parameter.ToString(), out int parsedSize))
            {
                decodeSize = parsedSize;
            }

            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(value.ToString()!, UriKind.Absolute);
                bitmap.DecodePixelWidth = decodeSize;
                bitmap.DecodePixelHeight = decodeSize;
                bitmap.CacheOption = BitmapCacheOption.Default;
                bitmap.EndInit();
                return bitmap;
            }
            catch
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
