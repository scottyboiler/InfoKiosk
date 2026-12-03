using System.Globalization;
using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class CalendarNavigationTests
{
    [Fact]
    public void Today_PreservesUpcomingThroughFivePmFilter()
    {
        var now = new DateTime(2026, 11, 30, 14, 30, 0);
        var cutoff = now.Date.AddHours(17);

        Assert.Equal($"[End] > '{now:g}' AND [Start] <= '{cutoff:g}'",
            MainWindow.BuildOutlookCalendarFilter(now.Date, now));
    }

    [Theory]
    [InlineData("2026-11-29", "2026-11-30")]
    [InlineData("2026-12-01", "2026-12-02")]
    [InlineData("2026-12-31", "2027-01-01")]
    [InlineData("2028-02-29", "2028-03-01")]
    public void OtherDay_IncludesOverlappingAppointmentsAndExcludesNextMidnight(string selected, string next)
    {
        DateTime date = DateTime.Parse(selected, CultureInfo.InvariantCulture);
        DateTime nextDate = DateTime.Parse(next, CultureInfo.InvariantCulture);
        var now = new DateTime(2026, 11, 30, 14, 30, 0);

        Assert.Equal($"[End] > '{date:g}' AND [Start] < '{nextDate:g}'",
            MainWindow.BuildOutlookCalendarFilter(date, now));
    }

    [Fact]
    public void RepeatedRefreshes_KeepTheSelectedDayEvenAfterMidnight()
    {
        var selectedDate = new DateTime(2026, 11, 29);
        var now = new DateTime(2026, 11, 30, 23, 55, 0);
        string expected = $"[End] > '{selectedDate:g}' AND [Start] < '{selectedDate.AddDays(1):g}'";

        Assert.Equal(expected, MainWindow.BuildOutlookCalendarFilter(selectedDate, now));
        Assert.Equal(expected, MainWindow.BuildOutlookCalendarFilter(selectedDate, now.AddMinutes(10)));
    }

    [Fact]
    public void LastRepresentableDay_DoesNotOverflow()
    {
        DateTime date = DateTime.MaxValue.Date;

        Assert.Equal($"[End] > '{date:g}'",
            MainWindow.BuildOutlookCalendarFilter(date, new DateTime(2026, 11, 30)));
    }
}
