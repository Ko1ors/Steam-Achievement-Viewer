using Sav.Common.Services;
using Sav.Infrastructure.Entities;
using Xunit;

namespace Sav.Tests;

public class PlayedSinceRefreshTests
{
    private static readonly DateTime RefreshMoment = new(2026, 12, 23, 21, 0, 0);

    [Fact]
    public void PlaytimeIncrease_MarksTheGameAsPlayed()
    {
        Assert.True(SteamService.PlayedSinceLastRefresh("10.5", "12"));
    }

    [Fact]
    public void UnchangedPlaytime_DoesNotMarkTheGameAsPlayed()
    {
        Assert.False(SteamService.PlayedSinceLastRefresh("10.5", "10.5"));
    }

    [Fact]
    public void FirstRecordedPlaytime_IsNotAnIncrease()
    {
        Assert.False(SteamService.PlayedSinceLastRefresh(null, "0.4"));
        Assert.False(SteamService.PlayedSinceLastRefresh(null, "0"));
        Assert.False(SteamService.PlayedSinceLastRefresh("", "52.3"));
        Assert.False(SteamService.PlayedSinceLastRefresh("5", null));
        Assert.False(SteamService.PlayedSinceLastRefresh("5", "abc"));
    }

    [Fact]
    public void TwoWeekPlaytime_CountsAsPlayedRecently()
    {
        Assert.True(SteamService.PlayedInLastTwoWeeks("5.9"));
        Assert.False(SteamService.PlayedInLastTwoWeeks("0"));
        Assert.False(SteamService.PlayedInLastTwoWeeks(null));
        Assert.False(SteamService.PlayedInLastTwoWeeks("   "));
    }

    [Fact]
    public void TwoWeekPlaytime_OnlyCountsAsGrowthWhenItActuallyGrew()
    {
        Assert.True(SteamService.TwoWeekPlaytimeGrew("1", "2.4"));
        Assert.False(SteamService.TwoWeekPlaytimeGrew("2.4", "2.4"));
        Assert.False(SteamService.TwoWeekPlaytimeGrew(null, "2.4"));
        Assert.False(SteamService.TwoWeekPlaytimeGrew("2.4", null));
    }

    [Fact]
    public void Refresh_KeepsSteamsDate_AndRecordsDetectionSeparately()
    {
        var playedThreeDaysAgo = RefreshMoment.AddDays(-3);
        var existing = ExistingGame(hours: "10", twoWeeks: "0", playedAt: playedThreeDaysAgo);

        var played = SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "12", twoWeeks: "2", playedAt: playedThreeDaysAgo), RefreshMoment);

        Assert.True(played);
        Assert.Equal(playedThreeDaysAgo, existing.LastPlayedAt);
        Assert.Equal(RefreshMoment, existing.PlayDetectedAt);
    }

    [Fact]
    public void Refresh_WithoutSteamDate_LeavesThePlayDateEmpty()
    {
        var existing = ExistingGame(hours: "20", twoWeeks: "0", playedAt: null);

        var played = SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "22", twoWeeks: "1.5", playedAt: null), RefreshMoment);

        Assert.True(played);
        Assert.Null(existing.LastPlayedAt);
        Assert.Equal(RefreshMoment, existing.PlayDetectedAt);
    }

    [Fact]
    public void Refresh_UnchangedLibrary_RecordsNoDetection()
    {
        var playedLongAgo = new DateTime(2026, 8, 1, 10, 0, 0);
        var existing = ExistingGame(hours: "30", twoWeeks: "0", playedAt: playedLongAgo);

        var played = SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "30", twoWeeks: "0", playedAt: playedLongAgo), RefreshMoment);

        Assert.False(played);
        Assert.Equal(playedLongAgo, existing.LastPlayedAt);
        Assert.Null(existing.PlayDetectedAt);
    }

    [Fact]
    public void Refresh_RepeatedEveryVisit_KeepsOneRealDate()
    {
        var realDate = RefreshMoment.AddDays(-2);
        var existing = ExistingGame(hours: "10", twoWeeks: "0", playedAt: realDate);

        SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "11", twoWeeks: "1", playedAt: realDate), RefreshMoment);
        SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "12", twoWeeks: "2", playedAt: realDate), RefreshMoment.AddHours(1));

        Assert.Equal(realDate, existing.LastPlayedAt);
        Assert.Equal(RefreshMoment.AddHours(1), existing.PlayDetectedAt);
    }

    [Fact]
    public void Refresh_KeepsAnEarlierDate_WhenSteamStopsReportingIt()
    {
        var realDate = RefreshMoment.AddDays(-5);
        var existing = ExistingGame(hours: "40", twoWeeks: "0", playedAt: realDate);

        SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "40", twoWeeks: "0", playedAt: null), RefreshMoment);

        Assert.Equal(realDate, existing.LastPlayedAt);
        Assert.Null(existing.PlayDetectedAt);
    }

    [Fact]
    public void Refresh_KeepsTheNewerDate_WhenSteamReturnsAnOlderOne()
    {
        var stored = RefreshMoment.AddDays(-1);
        var older = RefreshMoment.AddDays(-5);
        var existing = ExistingGame(hours: "40", twoWeeks: "0", playedAt: stored);

        SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "40", twoWeeks: "0", playedAt: older), RefreshMoment);

        Assert.Equal(stored, existing.LastPlayedAt);
    }

    [Fact]
    public void Refresh_AdvancesTheDate_WhenSteamReturnsANewerOne()
    {
        var stored = RefreshMoment.AddDays(-5);
        var newer = RefreshMoment.AddDays(-1);
        var existing = ExistingGame(hours: "40", twoWeeks: "0", playedAt: stored);

        SteamService.ApplyRefreshedPlayState(existing,
            RefreshedGame(hours: "41", twoWeeks: "1", playedAt: newer), RefreshMoment);

        Assert.Equal(newer, existing.LastPlayedAt);
    }

    private static UserGameEntity ExistingGame(string hours, string twoWeeks, DateTime? playedAt) => new()
    {
        UserId = "76561198000000003",
        AppID = "10",
        HoursOnRecord = hours,
        HoursLast2Weeks = twoWeeks,
        LastPlayedAt = playedAt,
        StatsLink = "https://steamcommunity.com/profiles/76561198000000003/stats/10",
    };

    private static UserGameEntity RefreshedGame(string hours, string twoWeeks, DateTime? playedAt) => new()
    {
        UserId = "76561198000000003",
        AppID = "10",
        HoursOnRecord = hours,
        HoursLast2Weeks = twoWeeks,
        LastPlayedAt = playedAt,
        StatsLink = "https://steamcommunity.com/profiles/76561198000000003/stats/10",
    };
}
