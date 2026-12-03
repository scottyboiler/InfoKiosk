using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class GetAlertsTests
{
    [Fact]
    public void BuildAlertListItemText_WhenAlertExists_ReturnsExpectedText()
    {
        DateOnly startDate = new DateOnly(2026, 3, 1);
        DateOnly endDate = new DateOnly(2026, 3, 1);
        TimeOnly endTime = new TimeOnly(11, 45, 0);

        WeatherAlert alert = new WeatherAlert
        {
            Severity = "Severe",
            Title = "Thunderstorm Warning",
            Description = "Strong storms expected.",
            StartDate = startDate,
            EndDate = endDate,
            EndTime = endTime,
            Url = "https://alerts.example/1"
        };

        string result = MainWindow.BuildAlertListItemText(alert);

        Assert.Equal($"Severe | Thunderstorm Warning | Ends: {endDate} {endTime}", result);
    }

    [Fact]
    public void BuildAlertListItemText_WhenAlertIsNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => MainWindow.BuildAlertListItemText(null!));
    }
}
