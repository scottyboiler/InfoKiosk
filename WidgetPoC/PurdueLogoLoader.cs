using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows.Media.Imaging;
using SkiaSharp;
using Svg.Skia;

namespace WidgetPoC
{
    internal static class PurdueLogoLoader
    {
        internal const string PurdueLogoUrl = "https://a.espncdn.com/i/teamlogos/ncaa/500/2509.png";
        private const int LogoSize = 64;

        internal static async Task LoadAsync(HttpClient client, IReadOnlyList<PurdueGame> games)
        {
            Task<BitmapSource?> purdueLogoTask = LoadLogoAsync(client, PurdueLogoUrl, false);
            Task<BitmapSource?>[] opponentLogoTasks = games.Select(game =>
                LoadLogoAsync(client, game.OpponentLogoUrl,
                    string.Equals(game.OpponentLogo?.MimeType, "image/svg+xml", StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            BitmapSource? purdueLogo = await purdueLogoTask;
            BitmapSource?[] opponentLogos = await Task.WhenAll(opponentLogoTasks);
            for (int i = 0; i < games.Count; i++)
            {
                games[i].PurdueLogoBitmap = purdueLogo;
                games[i].OpponentLogoBitmap = opponentLogos[i];
            }
        }

        private static async Task<BitmapSource?> LoadLogoAsync(HttpClient client, string? url, bool isSvg)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                Debug.WriteLine("Purdue schedule: opponent logo URL is missing.");
                return null;
            }

            try
            {
                byte[] data = await client.GetByteArrayAsync(url);
                return await Task.Run(() => DecodeLogo(data, isSvg));
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"Failed to download Purdue schedule logo '{url}': {ex.Message}");
                return null;
            }
            catch (TaskCanceledException ex)
            {
                Debug.WriteLine($"Timed out downloading Purdue schedule logo '{url}': {ex.Message}");
                return null;
            }
            catch (IOException ex)
            {
                Debug.WriteLine($"Failed to decode Purdue schedule logo '{url}': {ex.Message}");
                return null;
            }
            catch (System.Xml.XmlException ex)
            {
                Debug.WriteLine($"Failed to decode Purdue schedule logo '{url}': {ex.Message}");
                return null;
            }
        }

        internal static BitmapSource DecodeLogo(byte[] data, bool isSvg)
        {
            using SKSurface surface = SKSurface.Create(new SKImageInfo(LogoSize, LogoSize));
            SKCanvas canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);

            if (isSvg)
            {
                using var svg = new SKSvg();
                using var input = new MemoryStream(data);
                SKPicture picture = svg.Load(input) ?? throw new InvalidDataException("Invalid SVG logo.");
                SKRect bounds = picture.CullRect;
                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    throw new InvalidDataException("SVG logo has invalid dimensions.");
                }
                float scale = Math.Min(LogoSize / bounds.Width, LogoSize / bounds.Height);
                canvas.Translate((LogoSize - bounds.Width * scale) / 2, (LogoSize - bounds.Height * scale) / 2);
                canvas.Scale(scale);
                canvas.Translate(-bounds.Left, -bounds.Top);
                canvas.DrawPicture(picture);
            }
            else
            {
                using SKBitmap bitmap = SKBitmap.Decode(data) ?? throw new InvalidDataException("Invalid raster logo.");
                float scale = Math.Min((float)LogoSize / bitmap.Width, (float)LogoSize / bitmap.Height);
                float width = bitmap.Width * scale;
                float height = bitmap.Height * scale;
                var destination = SKRect.Create((LogoSize - width) / 2, (LogoSize - height) / 2, width, height);
                canvas.DrawBitmap(bitmap, destination, new SKSamplingOptions(SKFilterMode.Linear));
            }

            using SKImage image = surface.Snapshot();
            using SKData encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            using var png = new MemoryStream(encoded.ToArray());
            var result = new BitmapImage();
            result.BeginInit();
            result.CacheOption = BitmapCacheOption.OnLoad;
            result.StreamSource = png;
            result.EndInit();
            result.Freeze();
            return result;
        }
    }
}
