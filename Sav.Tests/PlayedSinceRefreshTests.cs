using Sav.Common.Mapping;
using Sav.Common.Models.SteamApi;
using Sav.Common.Repositories;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;
using Xunit;

namespace Sav.Tests;

/// <summary>
/// Steam's owned-games response can omit the last-played timestamp, so the library update has to
/// treat growing playtime as "played since the last refresh". Without it a game that was played
/// would never be re-synced and the recent reports would stay empty.
/// </summary>
public class PlayedSinceRefreshTests
{
    [Fact]
    public void PlaytimeIncrease_MarksTheGameAsPlayed()
    {
        var existing = ExistingGame(hours: "10.5");
        var refreshed = RefreshedGame(hours: "12");

        var played = SteamService.PlayedSinceLastRefresh(existing.HoursOnRecord, refreshed.HoursOnRecord);

        Assert.True(played);
    }

    [Fact]
    public void UnchangedPlaytime_DoesNotMarkTheGameAsPlayed()
    {
        Assert.False(SteamService.PlayedSinceLastRefresh("10.5", "10.5"));
    }

    [Fact]
    public void FirstRecordedPlaytime_CountsOnlyWhenThereIsSome()
    {
        Assert.True(SteamService.PlayedSinceLastRefresh(null, "0.4"));
        Assert.False(SteamService.PlayedSinceLastRefresh(null, "0"));
        Assert.False(SteamService.PlayedSinceLastRefresh("5", null));
    }

    [Fact]
    public void TwoWeekPlaytime_CountsAsPlayedRecently()
    {
        Assert.True(SteamService.PlayedInLastTwoWeeks("5.9"));
        Assert.False(SteamService.PlayedInLastTwoWeeks("0"));
        Assert.False(SteamService.PlayedInLastTwoWeeks(null));
        Assert.False(SteamService.PlayedInLastTwoWeeks("   "));
    }

    private static UserGameEntity ExistingGame(string hours) => new()
    {
        UserId = "76561198000000003",
        AppID = "10",
        HoursOnRecord = hours,
    };

    private static Game RefreshedGame(string hours) => new()
    {
        AppID = "10",
        HoursOnRecord = hours,
    };
}
