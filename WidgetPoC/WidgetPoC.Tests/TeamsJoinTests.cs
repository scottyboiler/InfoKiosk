using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class TeamsJoinTests
{
    [Theory]
    [InlineData("Join: https://teams.microsoft.com/l/meetup-join/19%3ameeting_123/0?context=%7B%22Tid%22%3A%22abc%22%7D", "https://teams.microsoft.com/l/meetup-join/19%3ameeting_123/0?context=%7B%22Tid%22%3A%22abc%22%7D")]
    [InlineData("Join (https://teams.microsoft.com/meet/123456789?p=secret).", "https://teams.microsoft.com/meet/123456789?p=secret")]
    [InlineData("<https://teams.microsoft.com/meet/123>", "https://teams.microsoft.com/meet/123")]
    [InlineData("https://example.com/meeting https://teams.microsoft.com/meet/123", "https://teams.microsoft.com/meet/123")]
    [InlineData("https://teams.microsoft.com/l/chat/123 https://teams.microsoft.com/meet/456", "https://teams.microsoft.com/meet/456")]
    [InlineData("https://teams.microsoft.com/meet/123 https://teams.microsoft.com/meet/456", "https://teams.microsoft.com/meet/123")]
    [InlineData("HTTPS://TEAMS.MICROSOFT.COM/meet/123", "HTTPS://TEAMS.MICROSOFT.COM/meet/123")]
    public void FindTeamsJoinUrl_ReturnsFirstTeamsMeetingOnly(string body, string expected)
    {
        Assert.Equal(expected, MainWindow.FindTeamsJoinUrl(body));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("An in-person meeting")]
    [InlineData("https://example.com/meet/123")]
    [InlineData("https://zoom.us/j/123")]
    [InlineData("https://teams.microsoft.com.evil.example/meet/123")]
    [InlineData("https://evilteams.microsoft.com/meet/123")]
    [InlineData("https://teams.microsoft.com@evil.example/meet/123")]
    [InlineData("https://user@teams.microsoft.com/meet/123")]
    [InlineData("https://teams.microsoft.com:8443/meet/123")]
    [InlineData("http://teams.microsoft.com/meet/123")]
    [InlineData("https://teams.microsoft.com/l/chat/123")]
    [InlineData("https://teams.microsoft.com/meet/")]
    [InlineData("https://teams.microsoft.com/l/meetup-join/")]
    [InlineData("https://teams.microsoft.com/meeting/123")]
    [InlineData("https://example.com/?url=https%3A%2F%2Fteams.microsoft.com%2Fmeet%2F123")]
    public void FindTeamsJoinUrl_IgnoresNonMeetingAndUntrustedUrls(string? body)
    {
        Assert.Null(MainWindow.FindTeamsJoinUrl(body));
    }

    [Fact]
    public void CalendarItem_JoinAvailabilityDoesNotChangeDisplayText()
    {
        var item = new CalendarItem(new DateTime(2026, 11, 30), "2:30 PM", "Planning", "Teams", true, "entry-id");
        Assert.False(item.HasTeamsJoinUrl);
        var meeting = item with { TeamsJoinUrl = "https://teams.microsoft.com/meet/123" };
        Assert.True(meeting.HasTeamsJoinUrl);
        Assert.Equal("2:30 PM — Planning (Teams)", meeting.DisplayText);
        Assert.Equal(item.DisplayText, meeting.DisplayText);
        Assert.Equal(item.EntryID, meeting.EntryID);
        Assert.True(meeting.IsHighlighted);
    }
}
