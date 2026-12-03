using System.IO;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class LightModeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Settings_DefaultToDarkAndRoundTripSelectedMode(bool lightMode)
    {
        Assert.False(new TimerSettings().LightMode);
        Assert.False(JsonSerializer.Deserialize<TimerSettings>("{}")!.LightMode);

        var source = new TimerSettings { LightMode = lightMode, EnableWeatherBasedBackground = true };
        TimerSettings clone = MainWindow.CloneTimerSettings(source);
        TimerSettings restored = JsonSerializer.Deserialize<TimerSettings>(JsonSerializer.Serialize(clone))!;

        Assert.Equal(lightMode, clone.LightMode);
        Assert.Equal(lightMode, restored.LightMode);
        Assert.True(restored.EnableWeatherBasedBackground);
    }

    [Theory]
    [InlineData("0", true, 0)]
    [InlineData("2", true, 2)]
    [InlineData("12", true, 12)]
    [InlineData("-1", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("", false, 0)]
    public void Dialog_PurdueGameCount_PopulatesValidatesAndRoundTrips(string input, bool valid, int expected)
    {
        RunOnSta(() =>
        {
            Assert.Equal(5, JsonSerializer.Deserialize<TimerSettings>("{}")!.PurdueGameCount);
            var dialog = new AppSettingsDialog(MainWindow.CloneTimerSettings(new TimerSettings { PurdueGameCount = 7 }));
            try
            {
                Assert.Equal("7", dialog.txtPurdueGameCount.Text);
                dialog.txtPurdueGameCount.Text = input;
                Assert.Equal(valid, dialog.TryBuildSettingsFromFields(out TimerSettings? updated, out string? error));
                if (valid)
                {
                    Assert.Null(error);
                    Assert.NotNull(updated);
                    TimerSettings restored = JsonSerializer.Deserialize<TimerSettings>(JsonSerializer.Serialize(updated))!;
                    Assert.Equal(expected, restored.PurdueGameCount);
                    Assert.Equal(expected, MainWindow.CloneTimerSettings(restored).PurdueGameCount);
                }
                else
                {
                    Assert.Null(updated);
                    Assert.Equal("PurdueGameCount must be a non-negative integer.", error);
                }
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Theory]
    [InlineData(MainWindow.PurdueSchedules.MensBasketball, "Men's Basketball")]
    [InlineData(MainWindow.PurdueSchedules.WomensBasketball, "Women's Basketball")]
    [InlineData(MainWindow.PurdueSchedules.Football, "Football")]
    [InlineData(MainWindow.PurdueSchedules.WomensVolleyball, "Women's Volleyball")]
    public void Dialog_PurdueSchedule_PopulatesAndRoundTrips(int scheduleId, string name)
    {
        RunOnSta(() =>
        {
            Assert.Equal(MainWindow.PurdueSchedules.MensBasketball, JsonSerializer.Deserialize<TimerSettings>("{}")!.PurdueScheduleId);
            var dialog = new AppSettingsDialog(MainWindow.CloneTimerSettings(new TimerSettings { PurdueScheduleId = scheduleId }));
            try
            {
                Assert.Equal(4, dialog.cmbPurdueSchedule.Items.Count);
                var selected = Assert.IsType<MainWindow.PurdueSchedules.ScheduleOption>(dialog.cmbPurdueSchedule.SelectedItem);
                Assert.Equal(scheduleId, selected.Id);
                Assert.Equal(name, selected.Name);
                Assert.True(dialog.TryBuildSettingsFromFields(out TimerSettings? updated, out string? error));
                Assert.Null(error);
                Assert.NotNull(updated);
                TimerSettings restored = JsonSerializer.Deserialize<TimerSettings>(JsonSerializer.Serialize(updated))!;
                Assert.Equal(scheduleId, MainWindow.CloneTimerSettings(restored).PurdueScheduleId);
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Fact]
    public void Dialog_PurdueSchedule_RejectsMissingOrUnsupportedSelection()
    {
        RunOnSta(() =>
        {
            var dialog = new AppSettingsDialog(new TimerSettings { PurdueScheduleId = -1 });
            try
            {
                Assert.Null(dialog.cmbPurdueSchedule.SelectedItem);
                Assert.False(dialog.TryBuildSettingsFromFields(out TimerSettings? updated, out string? error));
                Assert.Null(updated);
                Assert.Equal("Select a Purdue schedule type.", error);
                dialog.cmbPurdueSchedule.SelectedValue = MainWindow.PurdueSchedules.Football;
                Assert.True(dialog.TryBuildSettingsFromFields(out updated, out error));
                Assert.Null(error);
                Assert.NotNull(updated);
                Assert.Equal(MainWindow.PurdueSchedules.Football, updated.PurdueScheduleId);
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dialog_PopulatesAndSavesModeWithoutChangingOtherSettings(bool lightMode)
    {
        RunOnSta(() =>
        {
            var dialog = new AppSettingsDialog(new TimerSettings
            {
                LightMode = lightMode,
                EnableWeatherBasedBackground = true,
                ContentRefreshIntervalMinutes = 17
            });
            try
            {
                Assert.Equal(lightMode, dialog.chkLightMode.IsChecked);
                Assert.Equal(Colors.Black, BrushColor(dialog.Background));
                dialog.chkLightMode.IsChecked = !lightMode;

                Assert.True(dialog.TryBuildSettingsFromFields(out TimerSettings? updated, out string? error));
                Assert.Null(error);
                Assert.NotNull(updated);
                Assert.Equal(!lightMode, updated.LightMode);
                Assert.True(updated.EnableWeatherBasedBackground);
                Assert.Equal(17, updated.ContentRefreshIntervalMinutes);
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Fact]
    public void ApplySettings_ThemesMainSurfacesAndRestoresOriginalDarkColors()
    {
        WithWindow((window, _) =>
        {
            var surfaces = new (FrameworkElement Element, string Key)[]
            {
                (window.TextBlockParent, "ChromeTextBrush"),
                (window.btnMinimize, "ChromeTextBrush"),
                (window.btnRefresh, "ChromeTextBrush"),
                (window.btnSettings, "ChromeTextBrush"),
                (window.btnClose, "ChromeTextBrush"),
                (window.txtNews, "PrimaryTextBrush"),
                (window.lstNews, "PrimaryTextBrush"),
                (window.lstSports, "PrimaryTextBrush"),
                (window.lstBreakingNews, "PrimaryTextBrush"),
                (window.txtSports, "SportsHeadingBrush"),
                (window.txtBreakingNews, "BreakingNewsHeadingBrush"),
                (window.txtCurrentConditions, "ConditionsTextBrush"),
                (window.TextBlockOutlookHeader, "CalendarHeadingBrush"),
                (window.btnPreviousOutlookDay, "CalendarHeadingBrush"),
                (window.btnNextOutlookDay, "CalendarHeadingBrush"),
                (window.btnTodayOutlookDay, "CalendarHeadingBrush"),
                (window.lstOutlook, "PrimaryTextBrush"),
                (window.TextBlockScratchPadHeader, "LinkBrush"),
                (window.RichTextBoxScratchPad, "ScratchPadTextBrush"),
                (window.TextBlockHtmlContentHeader, "CommuteHeadingBrush"),
                (window.TextBlockFavLinksHeader, "FavoriteLinksHeadingBrush"),
                (window.TextBlockSportsTickerHeader, "ScoreHeadingBrush"),
                (window.chkShowMlb, "ChromeTextBrush"),
                (window.chkShowCfb, "ChromeTextBrush"),
                (window.chkShowNfl, "ChromeTextBrush"),
                (window.chkShowCbb, "ChromeTextBrush")
                //(window.txtPurdueSchedule, "ScoreHeadingBrush"),
                //(window.txtPurdueScheduleDetails, "ScoreHeadingBrush")
            };

            window.ApplyTimerSettings(new TimerSettings { LightMode = false });
            Color[] darkColors = surfaces.Select(surface => ForegroundColor(surface.Element)).ToArray();
            Assert.Equal(Colors.White, ForegroundColor(window.lstNews));
            Assert.Equal(Colors.BlanchedAlmond, ForegroundColor(window.TextBlockParent));
            Assert.Equal(Colors.Cornsilk, ForegroundColor(window.RichTextBoxScratchPad));

            window.ApplyTimerSettings(new TimerSettings { LightMode = true });
            foreach (var surface in surfaces)
            {
                Assert.Equal(BrushColor(window.FindResource(surface.Key)), ForegroundColor(surface.Element));
            }
            Assert.Equal(Color.FromRgb(32, 44, 56), ForegroundColor(window.lstNews));
            Assert.Equal(ForegroundColor(window.RichTextBoxScratchPad), BrushColor(window.RichTextBoxScratchPad.CaretBrush));

            window.ApplyTimerSettings(new TimerSettings { LightMode = false });
            Assert.Equal(darkColors, surfaces.Select(surface => ForegroundColor(surface.Element)).ToArray());
        });
    }

    [Fact]
    public void LightPalette_TextHasAtLeastFourPointFiveToOneContrast()
    {
        WithWindow((window, _) =>
        {
            window.ApplyTimerSettings(new TimerSettings { LightMode = true });
            var gradient = Assert.IsType<LinearGradientBrush>(window.Background);
            Assert.Equal(new Point(0, 0), gradient.StartPoint);
            Assert.Equal(BrushMappingMode.Absolute, gradient.MappingMode);
            double extent = (window.Width + window.Height) / 2.0;
            Assert.Equal(new Point(extent, extent), gradient.EndPoint);
            Assert.Equal(new[] { "#FFF0EEE9", "#FFE3E4E6", "#FFD6DADE", "#FFE2E7EA", "#FFDADFDB" },
                gradient.GradientStops.Select(stop => stop.Color.ToString()).ToArray());
            Assert.Equal(new[] { 0.0, 0.25, 0.5, 0.75, 1.0 },
                gradient.GradientStops.Select(stop => stop.Offset).ToArray());

            string[] textKeys =
            {
                "PrimaryTextBrush", "ChromeTextBrush", "ConditionsTextBrush", "SportsHeadingBrush",
                "BreakingNewsHeadingBrush", "CalendarHeadingBrush", "CalendarHighlightBrush", "LinkBrush",
                "ScratchPadTextBrush", "CommuteHeadingBrush", "ScoreHeadingBrush", "FavoriteLinksHeadingBrush",
                "AlertWarningBrush", "AlertClearBrush"
            };
            foreach (string key in textKeys)
            {
                Color foreground = BrushColor(window.FindResource(key));
                foreach (GradientStop stop in gradient.GradientStops)
                {
                    Assert.True(Contrast(foreground, stop.Color) >= 4.5, $"{key} against {stop.Color}");
                }
            }

            foreach (string stateKey in new[] { "ButtonHoverBrush", "ButtonPressedBrush" })
            {
                Color background = BrushColor(window.FindResource(stateKey));
                Assert.True(Contrast(BrushColor(window.FindResource("PrimaryTextBrush")), background) >= 4.5);
                Assert.True(Contrast(BrushColor(window.FindResource("ChromeTextBrush")), background) >= 4.5);
            }

            ResourceDictionary light = window.Resources.MergedDictionaries[0];
            window.ApplyTimerSettings(new TimerSettings { LightMode = false });
            Assert.Equal(light.Keys.Cast<string>().OrderBy(key => key).ToArray(),
                window.Resources.MergedDictionaries[0].Keys.Cast<string>().OrderBy(key => key).ToArray());
        });
    }

    [Theory]
    [InlineData(2400, 1200)]
    [InlineData(1200, 2400)]
    [InlineData(1920, 1080)]
    public void LightGradient_PreservesFortyFiveDegreesAndFullCoverageAfterResize(double width, double height)
    {
        WithWindow((window, _) =>
        {
            window.ApplyTimerSettings(new TimerSettings { LightMode = true });
            window.UpdateLightGradientGeometry(new Size(width, height));

            var gradient = Assert.IsType<LinearGradientBrush>(window.Background);
            Assert.Equal(BrushMappingMode.Absolute, gradient.MappingMode);
            Assert.Equal(new Point(0, 0), gradient.StartPoint);
            Assert.Equal(45.0, Math.Atan2(gradient.EndPoint.Y, gradient.EndPoint.X) * 180.0 / Math.PI, 6);
            Assert.Equal(width + height, gradient.EndPoint.X + gradient.EndPoint.Y);
        });
    }

    [Fact]
    public void ScoreLists_KeepOriginalColorsTemplatesAndEffectsInBothModes()
    {
        WithWindow((window, _) =>
        {
            ListBox[] lists = { window.lstFavoriteTeams, window.lstTicker, window.lstPurdueSchedule };
            string[] templates = lists.Select(list => XamlWriter.Save(list.ItemTemplate)).ToArray();
            string[] containers = lists.Select(list => XamlWriter.Save(list.ItemContainerStyle)).ToArray();
            Assert.Equal(2, Grid.GetRow(window.lstPurdueSchedule));
            foreach (bool lightMode in new[] { false, true, false })
            {
                window.ApplyTimerSettings(new TimerSettings { LightMode = lightMode });
                Assert.Equal(Colors.AntiqueWhite, BrushColor(window.lstFavoriteTeams.Foreground));
                Assert.Equal(Colors.White, BrushColor(window.lstTicker.Foreground));
                Assert.Equal(Colors.Transparent, BrushColor(window.lstFavoriteTeams.Background));
                Assert.Equal(Colors.Transparent, BrushColor(window.lstTicker.Background));
                Assert.Equal(Colors.AntiqueWhite, BrushColor(window.lstPurdueSchedule.Foreground));
                Assert.Equal(Colors.Transparent, BrushColor(window.lstPurdueSchedule.Background));
                Assert.Equal(templates, lists.Select(list => XamlWriter.Save(list.ItemTemplate)).ToArray());
                Assert.Equal(containers, lists.Select(list => XamlWriter.Save(list.ItemContainerStyle)).ToArray());

                var favoriteCard = Assert.IsType<Border>(window.lstFavoriteTeams.ItemTemplate.LoadContent());
                var tickerCard = Assert.IsType<Border>(window.lstTicker.ItemTemplate.LoadContent());
                var purdueCard = Assert.IsType<Border>(window.lstPurdueSchedule.ItemTemplate.LoadContent());
                Assert.Equal(Colors.Black, BrushColor(favoriteCard.Background));
                Assert.Equal(Colors.DarkSlateGray, BrushColor(tickerCard.Background));
                Assert.Equal(Colors.Black, BrushColor(purdueCard.Background));
                foreach (Border card in new[] { favoriteCard, tickerCard, purdueCard })
                {
                    Assert.Equal(Colors.AntiqueWhite, BrushColor(card.BorderBrush));
                    Assert.Equal(Colors.AntiqueWhite, Assert.IsType<DropShadowEffect>(card.Effect).Color);
                }
            }
        });
    }

    [Theory]
    [InlineData("home", false, "Purdue vs.")]
    [InlineData("away", false, "Purdue @")]
    [InlineData("away", true, "Purdue (neutral)")]
    [InlineData(null, false, "Purdue")]
    public void PurdueScheduleCard_DisplaysBothTeamsLogosAndEasternStartTime(string? venueType, bool neutralEvent, string expectedPurdueName)
    {
        WithWindow((window, _) =>
        {
            var purdueLogo = System.Windows.Media.Imaging.BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
            var opponentLogo = System.Windows.Media.Imaging.BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
            var game = new PurdueGame
            {
                OpponentName = "Example University",
                VenueType = venueType,
                NeutralEvent = neutralEvent,
                Datetime = new DateTimeOffset(2026, 12, 3, 1, 0, 0, TimeSpan.Zero),
                PurdueLogoBitmap = purdueLogo,
                OpponentLogoBitmap = opponentLogo
            };
            var card = Assert.IsType<Border>(window.lstPurdueSchedule.ItemTemplate.LoadContent());
            card.DataContext = game;
            var frame = new System.Windows.Threading.DispatcherFrame();
            card.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);

            var content = Assert.IsType<StackPanel>(card.Child);
            var purdue = Assert.IsType<Grid>(content.Children[0]);
            var opponent = Assert.IsType<Grid>(content.Children[1]);
            Assert.Same(purdueLogo, Assert.IsType<Image>(purdue.Children[0]).Source);
            Assert.Equal(expectedPurdueName, Assert.IsType<TextBlock>(purdue.Children[1]).Text);
            Assert.Same(opponentLogo, Assert.IsType<Image>(opponent.Children[0]).Source);
            Assert.Equal("Example University", Assert.IsType<TextBlock>(opponent.Children[1]).Text);
            Assert.Equal("Wed 12/2 8:00 PM ET", Assert.IsType<TextBlock>(content.Children[2]).Text);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeatherRefresh_PreservesLightGradientAndRestoresDarkFallback(bool weatherEnabled)
    {
        WithWindow((window, _) =>
        {
            window.ApplyTimerSettings(new TimerSettings { LightMode = true, EnableWeatherBasedBackground = weatherEnabled });
            Brush lightBackground = window.Background;
            Task refresh = window.UpdateWeatherBackgroundAsync();
            Assert.True(refresh.IsCompletedSuccessfully);
            refresh.GetAwaiter().GetResult();
            Assert.Same(lightBackground, window.Background);

            window.ApplyTimerSettings(new TimerSettings { LightMode = false, EnableWeatherBasedBackground = false });
            window.UpdateWeatherBackgroundAsync().GetAwaiter().GetResult();
            var gradient = Assert.IsType<LinearGradientBrush>(window.Background);
            Assert.Equal(new[] { "#FF060606", "#FF101010", "#FF1A1A1A", "#FF262626", "#FF020202" },
                gradient.GradientStops.Select(stop => stop.Color.ToString()).ToArray());
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Alerts_KeepContentAndSemanticColorsAcrossRefreshAndThemeChanges(bool lightMode, bool hasAlerts)
    {
        WithWindow((window, _) =>
        {
            var alerts = new List<WeatherAlert>();
            string expected = "No active alerts";
            string key = "AlertClearBrush";
            if (hasAlerts)
            {
                var alert = new WeatherAlert { Severity = "Severe", Title = "Thunderstorm Warning" };
                alerts.Add(alert);
                expected = MainWindow.BuildAlertListItemText(alert);
                key = "AlertWarningBrush";
            }

            foreach (bool mode in new[] { lightMode, !lightMode })
            {
                window.ApplyTimerSettings(new TimerSettings { LightMode = mode });
                window.WriteAlertsAsync(_ => Task.FromResult(alerts)).GetAwaiter().GetResult();
                var item = Assert.IsType<ListViewItem>(Assert.Single(window.lstAlerts.Items.Cast<object>()));
                Assert.Equal(expected, item.Content);
                Assert.Equal(BrushColor(window.FindResource(key)), ForegroundColor(window.lstAlerts));
                Assert.Equal(ForegroundColor(window.lstAlerts), ForegroundColor(window.txtCriticalAlerts));

                window.ApplyTimerSettings(new TimerSettings { LightMode = !mode });
                Assert.Equal(BrushColor(window.FindResource(key)), ForegroundColor(window.lstAlerts));
                Assert.Equal(expected, item.Content);
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScratchPad_SaveAndReopenPreserveThemeBindingAndCustomFormatting(bool lightMode)
    {
        WithWindow((window, filePath) =>
        {
            window.ApplyTimerSettings(new TimerSettings { LightMode = lightMode });
            var normal = new Run("Normal ");
            var custom = new Run("Blue") { Foreground = Brushes.Blue, FontWeight = FontWeights.Bold };
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(normal);
            paragraph.Inlines.Add(custom);
            window.RichTextBoxScratchPad.Document = new FlowDocument(paragraph);
            window.TextBlockScratchPadHeader.Text = "Scratch Pad (notes.rtf)";

            Assert.True(window.SaveScratchPadToFile(filePath));
            Assert.True(DependencyPropertyHelper.GetValueSource(window.RichTextBoxScratchPad, Control.ForegroundProperty).IsExpression);
            Assert.Equal(BrushColor(window.FindResource("ScratchPadTextBrush")), ForegroundColor(window.RichTextBoxScratchPad));
            Assert.Equal(Colors.Blue, BrushColor(custom.Foreground));

            using (var stream = File.OpenRead(filePath))
            {
                var external = new FlowDocument();
                var range = new TextRange(external.ContentStart, external.ContentEnd);
                range.Load(stream, DataFormats.Rtf);
                Assert.Equal("Normal Blue\r\n", range.Text);
                Assert.Equal(Colors.Black, BrushColor(Descendants<Run>(external).First(run => run.Text.Contains("Normal")).Foreground));
                Run blue = Descendants<Run>(external).First(run => run.Text.Contains("Blue"));
                Assert.Equal(Colors.Blue, BrushColor(blue.Foreground));
                Assert.Equal(FontWeights.Bold, blue.FontWeight);
            }

            window.ApplyTimerSettings(new TimerSettings { LightMode = !lightMode });
            Assert.Equal(BrushColor(window.FindResource("ScratchPadTextBrush")), ForegroundColor(window.RichTextBoxScratchPad));
            Assert.False(window.TextBlockScratchPadHeader.Text.EndsWith("*)", StringComparison.Ordinal));
            Assert.Equal(Colors.Blue, BrushColor(custom.Foreground));
            Assert.Equal(FontWeights.Bold, custom.FontWeight);

            window.RestoreScratchPad(new UserPreferences { LastSavedScratchPadFilePath = filePath });
            FlowDocument restored = window.RichTextBoxScratchPad.Document;
            Assert.Equal("Normal Blue\r\n", new TextRange(restored.ContentStart, restored.ContentEnd).Text);
            Run restoredNormal = Descendants<Run>(restored).First(run => run.Text.Contains("Normal"));
            Assert.Equal(BrushColor(window.FindResource("ScratchPadTextBrush")), BrushColor(restoredNormal.Foreground));
        });
    }

    private static Color ForegroundColor(FrameworkElement element)
    {
        return BrushColor(element.GetValue(TextElement.ForegroundProperty));
    }

    private static Color BrushColor(object brush)
    {
        return Assert.IsType<SolidColorBrush>(brush).Color;
    }

    private static double Contrast(Color first, Color second)
    {
        double firstLuminance = Luminance(first);
        double secondLuminance = Luminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05) / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private static double Luminance(Color color)
    {
        return 0.2126 * LinearChannel(color.R) + 0.7152 * LinearChannel(color.G) + 0.0722 * LinearChannel(color.B);
    }

    private static double LinearChannel(byte channel)
    {
        double value = channel / 255.0;
        if (value <= 0.04045)
        {
            return value / 12.92;
        }
        else
        {
            return Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (object child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is T match)
            {
                yield return match;
            }
            if (child is DependencyObject dependencyObject)
            {
                foreach (T descendant in Descendants<T>(dependencyObject))
                {
                    yield return descendant;
                }
            }
        }
    }

    private static void WithWindow(Action<MainWindow, string> action)
    {
        RunOnSta(() =>
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".rtf");
            var window = new MainWindow();
            try
            {
                Assert.True(window.SaveScratchPadToFile(path));
                action(window, path);
            }
            finally
            {
                window.Close();
                File.Delete(path);
            }
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }
}
