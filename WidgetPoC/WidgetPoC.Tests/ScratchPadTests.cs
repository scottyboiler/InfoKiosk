using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class ScratchPadTests
{
    [Fact]
    public void ReadScratchPadDocument_PlainText_LoadsVisibleText()
    {
        RunOnSta(() =>
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("First line\r\nSecond line"));
            FlowDocument document = MainWindow.ReadScratchPadDocument(stream, "notes.txt");
            var box = new RichTextBox { Foreground = Brushes.Cornsilk, Document = document };
            var range = new TextRange(document.ContentStart, document.ContentEnd);

            Assert.Equal("First line\r\nSecond line\r\n", range.Text);
            Assert.Equal(Colors.Cornsilk, Assert.IsType<SolidColorBrush>(range.GetPropertyValue(TextElement.ForegroundProperty)).Color);
        });
    }

    [Fact]
    public void ReadScratchPadDocument_Rtf_RestoresVisibleTextAndFormatting()
    {
        RunOnSta(() =>
        {
            var source = new RichTextBox { Foreground = Brushes.Black };
            source.Document.Blocks.Clear();
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(new Run("Normal "));
            paragraph.Inlines.Add(new Run("Bold") { FontWeight = FontWeights.Bold });
            paragraph.Inlines.Add(new Run(" Blue") { Foreground = Brushes.Blue });
            source.Document.Blocks.Add(paragraph);
            var sourceRange = new TextRange(source.Document.ContentStart, source.Document.ContentEnd);
            using var stream = new MemoryStream();
            sourceRange.Save(stream, DataFormats.Rtf);
            stream.Position = 0;

            FlowDocument document = MainWindow.ReadScratchPadDocument(stream, "NOTES.RTF");
            var box = new RichTextBox { Foreground = Brushes.Cornsilk, Document = document };
            var range = new TextRange(document.ContentStart, document.ContentEnd);

            Assert.Equal("Normal Bold Blue\r\n", range.Text);
            TextRange normal = FindText(document, "Normal ");
            TextRange bold = FindText(document, "Bold");
            TextRange blue = FindText(document, " Blue");
            Assert.Equal(Colors.Cornsilk, Assert.IsType<SolidColorBrush>(normal.GetPropertyValue(TextElement.ForegroundProperty)).Color);
            Assert.Equal(FontWeights.Bold, bold.GetPropertyValue(TextElement.FontWeightProperty));
            Assert.Equal(Colors.Blue, Assert.IsType<SolidColorBrush>(blue.GetPropertyValue(TextElement.ForegroundProperty)).Color);

            box.Foreground = Brushes.Black;
            using var saved = new MemoryStream();
            range.Save(saved, DataFormats.Rtf);
            saved.Position = 0;
            var externalDocument = new FlowDocument();
            var externalRange = new TextRange(externalDocument.ContentStart, externalDocument.ContentEnd);
            externalRange.Load(saved, DataFormats.Rtf);
            Assert.Equal(Colors.Black, Assert.IsType<SolidColorBrush>(FindText(externalDocument, "Normal ").GetPropertyValue(TextElement.ForegroundProperty)).Color);
            Assert.Equal(Colors.Blue, Assert.IsType<SolidColorBrush>(FindText(externalDocument, " Blue").GetPropertyValue(TextElement.ForegroundProperty)).Color);
        });
    }

    [Fact]
    public void SettingsAndPreferences_RoundTripRememberedPathAndOption()
    {
        var defaults = JsonSerializer.Deserialize<TimerSettings>("{}");
        Assert.NotNull(defaults);
        Assert.True(defaults.ReopenLastScratchPad);

        var settings = new TimerSettings { ReopenLastScratchPad = true };
        var preferences = new UserPreferences { LastSavedScratchPadFilePath = @"C:\Notes\scratch.rtf", ShowMlbGames = false };
        TimerSettings? restoredSettings = JsonSerializer.Deserialize<TimerSettings>(JsonSerializer.Serialize(settings));
        UserPreferences? restoredPreferences = JsonSerializer.Deserialize<UserPreferences>(JsonSerializer.Serialize(preferences));

        Assert.NotNull(restoredSettings);
        Assert.True(restoredSettings.ReopenLastScratchPad);
        Assert.NotNull(restoredPreferences);
        Assert.Equal(preferences.LastSavedScratchPadFilePath, restoredPreferences.LastSavedScratchPadFilePath);
        Assert.False(restoredPreferences.ShowMlbGames);
    }

    [Fact]
    public void Settings_ExplicitOptOut_RemainsDisabled()
    {
        TimerSettings? settings = JsonSerializer.Deserialize<TimerSettings>("{\"ReopenLastScratchPad\":false}");

        Assert.NotNull(settings);
        Assert.False(settings.ReopenLastScratchPad);
    }

    [Fact]
    public void PreferencesPath_IsAnchoredToApplicationDirectory()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "userprefs.json"), MainWindow.UserPreferencesFilePath);
    }

    [Theory]
    [InlineData(".txt")]
    [InlineData(".rtf")]
    public void RestoreScratchPad_DefaultSettings_ReopensRememberedFile(string extension)
    {
        RunOnSta(() =>
        {
            string filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
            try
            {
                var source = new FlowDocument(new Paragraph(new Run("Most recently saved notes")));
                using (var stream = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write))
                {
                    var range = new TextRange(source.ContentStart, source.ContentEnd);
                    if (extension == ".rtf")
                    {
                        range.Save(stream, DataFormats.Rtf);
                    }
                    else
                    {
                        range.Save(stream, DataFormats.Text);
                    }
                }

                var window = new MainWindow();
                try
                {
                    window.RestoreScratchPad(new UserPreferences { LastSavedScratchPadFilePath = filePath });

                    FlowDocument document = window.RichTextBoxScratchPad.Document;
                    Assert.Equal("Most recently saved notes\r\n", new TextRange(document.ContentStart, document.ContentEnd).Text);
                    Assert.Contains(Path.GetFileName(filePath), window.TextBlockScratchPadHeader.Text);
                }
                finally
                {
                    window.Close();
                }
            }
            finally
            {
                File.Delete(filePath);
            }
        });
    }

    private static TextRange FindText(FlowDocument document, string text)
    {
        TextPointer? position = document.ContentStart;
        while (position != null)
        {
            if (position.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
            {
                string run = position.GetTextInRun(LogicalDirection.Forward);
                int index = run.IndexOf(text, StringComparison.Ordinal);
                if (index >= 0)
                {
                    TextPointer start = position.GetPositionAtOffset(index, LogicalDirection.Forward)!;
                    TextPointer end = start.GetPositionAtOffset(text.Length, LogicalDirection.Forward)!;
                    return new TextRange(start, end);
                }
            }

            position = position.GetNextContextPosition(LogicalDirection.Forward);
        }

        throw new InvalidOperationException($"Text not found: {text}");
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
