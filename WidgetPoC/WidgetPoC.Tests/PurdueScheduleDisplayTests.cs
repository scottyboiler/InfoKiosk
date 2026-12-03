using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class PurdueScheduleDisplayTests
{
    [Theory]
    [InlineData("2026-12-06T01:00:00Z", "null", null, false, "Sat 12/5 8:00 PM ET")]
    [InlineData("2026-07-06T01:00:00Z", "false", null, false, "Sun 7/5 9:00 PM ET")]
    [InlineData("2026-12-06T17:00:00Z", "\"time_tba\"", null, false, "Sun 12/6 Time TBA")]
    [InlineData("2026-12-06T17:00:00Z", "\"time_tba\"", "3 or 8 PM", false, "Sun 12/6 3 or 8 PM")]
    [InlineData("2026-12-06T17:00:00Z", "true", "3 or 8 PM", true, "Sun 12/6 Time TBA")]
    public void DisplayGameDateTime_UsesEasternTimeOrTba(
        string datetime, string tba, string? tbaText, bool hideTbaText, string expected)
    {
        var game = JsonSerializer.Deserialize<PurdueGame>($$"""
            {"Datetime":"{{datetime}}","Tba":{{tba}}}
            """)!;
        game.TbaText = tbaText;
        game.HideTbaText = hideTbaText;
        Assert.Equal(expected, game.DisplayGameDateTime);
    }

    [Theory]
    [InlineData("home", false, "Purdue vs.")]
    [InlineData("AWAY", false, "Purdue @")]
    [InlineData("home", true, "Purdue (neutral)")]
    [InlineData("neutral", false, "Purdue (neutral)")]
    [InlineData(null, false, "Purdue")]
    [InlineData("unknown", false, "Purdue")]
    public void DisplayPurdueName_UsesApiVenue(string? venueType, bool neutralEvent, string expected)
    {
        string json = JsonSerializer.Serialize(new { venue_type = venueType, neutral_event = neutralEvent });
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        PurdueGame game = JsonSerializer.Deserialize<PurdueGame>(json, options)!;
        Assert.Equal(expected, game.DisplayPurdueName);
    }

    [Fact]
    public void DisplayOpponentName_UsesSchoolNameOrTbaWhenOpponentMissing()
    {
        var game = new PurdueGame { OpponentSchoolName = "Example School" };
        Assert.Equal("Example School", game.DisplayOpponentName);
        game.OpponentSchoolName = null;
        Assert.Equal("Opponent TBA", game.DisplayOpponentName);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 3)]
    public async Task GetPurdueScheduleGamesAsync_UsesConfiguredLimit(int count, int expectedCount)
    {
        using var bitmap = new SKBitmap(1, 1);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var handler = new ScheduleHandler(png.ToArray());
        using var client = new HttpClient(handler);

        List<PurdueGame> games = await MainWindow.GetPurdueScheduleGamesAsync(client, count);

        Assert.Equal(expectedCount, games.Count);
        Assert.Equal(Enumerable.Range(1, expectedCount), games.Select(game => game.Id));
        if (count == 0)
        {
            Assert.Equal(0, handler.RequestCount);
        }
        else
        {
            Assert.Equal(2, handler.RequestCount);
            Assert.Contains("filter%5Bschedule_id%5D=840", handler.ScheduleQuery, StringComparison.OrdinalIgnoreCase);
            Assert.All(games, game => Assert.NotNull(game.PurdueLogoBitmap));
        }
    }

    [Theory]
    [InlineData(MainWindow.PurdueSchedules.Football)]
    [InlineData(MainWindow.PurdueSchedules.WomensBasketball)]
    [InlineData(MainWindow.PurdueSchedules.WomensVolleyball)]
    public async Task GetPurdueScheduleGamesAsync_RequestsSpecifiedSchedule(int scheduleId)
    {
        using var bitmap = new SKBitmap(1, 1);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var handler = new ScheduleHandler(png.ToArray());
        using var client = new HttpClient(handler);

        List<PurdueGame> games = await MainWindow.GetPurdueScheduleGamesAsync(client, 1, scheduleId);

        Assert.Single(games);
        Assert.Contains($"filter%5Bschedule_id%5D={scheduleId}", handler.ScheduleQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetPurdueScheduleGamesAsync_RejectsNegativeCount()
    {
        var handler = new ScheduleHandler(Array.Empty<byte>());
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => MainWindow.GetPurdueScheduleGamesAsync(client, -1));
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task LoadAsync_DecodesSvgWebpAndPurduePng()
    {
        byte[] svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20\" height=\"20\"><rect width=\"20\" height=\"20\" fill=\"red\"/></svg>");
        using var bitmap = new SKBitmap(20, 20);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Blue);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var webp = image.Encode(SKEncodedImageFormat.Webp, 100);
        using var client = new HttpClient(new LogoHandler(png.ToArray(), svg, webp.ToArray()));
        var games = new[]
        {
            new PurdueGame { OpponentLogo = new PurdueLogo { Url = "https://example.test/one.svg", MimeType = "image/svg+xml" } },
            new PurdueGame { OpponentLogo = new PurdueLogo { Url = "https://example.test/two.webp", MimeType = "image/webp" } }
        };

        await PurdueLogoLoader.LoadAsync(client, games);

        Assert.NotNull(games[0].PurdueLogoBitmap);
        Assert.Same(games[0].PurdueLogoBitmap, games[1].PurdueLogoBitmap);
        AssertLogoColor(games[0].PurdueLogoBitmap!, Colors.Blue);
        AssertLogoColor(Assert.IsAssignableFrom<BitmapSource>(games[0].OpponentLogoBitmap), Colors.Red);
        AssertLogoColor(Assert.IsAssignableFrom<BitmapSource>(games[1].OpponentLogoBitmap), Colors.Blue);
    }

    private static void AssertLogoColor(BitmapSource source, Color expected)
    {
        Assert.True(source.IsFrozen);
        Assert.Equal(64, source.PixelWidth);
        Assert.Equal(64, source.PixelHeight);
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        byte[] pixel = new byte[4];
        converted.CopyPixels(new System.Windows.Int32Rect(32, 32, 1, 1), pixel, 4, 0);
        Assert.InRange(pixel[0], Math.Max(0, expected.B - 5), Math.Min(255, expected.B + 5));
        Assert.InRange(pixel[1], Math.Max(0, expected.G - 5), Math.Min(255, expected.G + 5));
        Assert.InRange(pixel[2], Math.Max(0, expected.R - 5), Math.Min(255, expected.R + 5));
        Assert.Equal(255, pixel[3]);
    }

    private sealed class ScheduleHandler(byte[] logo) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string ScheduleQuery { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            if (request.RequestUri!.AbsolutePath.EndsWith("schedule-events", StringComparison.Ordinal))
            {
                ScheduleQuery = request.RequestUri.Query;
                string json = "{\"data\":[{\"id\":1},{\"id\":2},{\"id\":3}],\"meta\":{\"last_page\":1}}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(logo) });
        }
    }

    private sealed class LogoHandler(byte[] purdue, byte[] svg, byte[] webp) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            byte[] data = purdue;
            if (request.RequestUri!.AbsolutePath.EndsWith(".svg", StringComparison.Ordinal))
            {
                data = svg;
            }
            else if (request.RequestUri.AbsolutePath.EndsWith(".webp", StringComparison.Ordinal))
            {
                data = webp;
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
        }
    }
}
