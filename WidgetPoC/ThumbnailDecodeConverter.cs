using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace WidgetPoC
{
    /// <summary>
    /// Converts a remote image URL into a <see cref="BitmapImage"/> decoded at a small target size.
    /// RSS thumbnails/logos can be several hundred pixels wide but are shown in a 60x60 box; decoding
    /// at the display size (and freezing) keeps only the pixels we render in memory instead of the
    /// full-resolution bitmap.
    /// </summary>
    public sealed class ThumbnailDecodeConverter : IValueConverter
    {
        public int DecodePixelWidth { get; set; } = 120;

        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string url || string.IsNullOrEmpty(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return null;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.DecodePixelWidth = DecodePixelWidth;
                bmp.UriSource = uri;
                bmp.EndInit();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
