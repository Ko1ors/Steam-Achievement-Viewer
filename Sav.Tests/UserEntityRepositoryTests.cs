using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sav.Common.Mapping;
using Sav.Common.Models;
using Sav.Common.Models.SteamApi;
using Sav.Common.Repositories;
using Sav.Common.Services;
using Sav.Infrastructure;
using Sav.Infrastructure.Entities;
using Sav.WebApp.Services;
using System.Diagnostics;
using Xunit;

namespace Sav.Tests;

public class UserEntityRepositoryTests : IDisposable
{
    private const string UserA = "76561198000000001";
    private const string UserB = "76561198000000002";
    private const string ShareGame = "10";
    private const string CompletedGame = "20";

    private readonly SqliteConnection _connection;
    private readonly SteamContext _context;
    private readonly UserEntityRepository _repository;

    public UserEntityRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SteamContext>()
            .UseSqlite(_connection)
            .UseLazyLoadingProxies()
            .Options;
        _context = new SteamContext(options);
        _context.Database.EnsureCreated();
        Seed();

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();
        _repository = new UserEntityRepository(mapper, _context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void ProfileRefresh_PreservesLocalTimestamps()
    {
        var stamp = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        var inserted = stamp.AddDays(-1);
        var existing = _context.Users.Single(u => u.SteamID64 == UserA);
        existing.Inserted = inserted;
        existing.LastAutoUpdateUtc = stamp;
        _context.SaveChanges();

        _repository.AddOrUpdate(MakeUser(UserA, "Renamed"));

        var saved = _context.Users.AsNoTracking().Single(u => u.SteamID64 == UserA);
        Assert.Equal("Renamed", saved.SteamID);
        Assert.Equal(stamp, saved.LastAutoUpdateUtc);
        Assert.Equal(inserted, saved.Inserted);
    }

    [Fact]
    public void PerGameClosest_OtherPlayersUnlock_DoesNotHideLocked()
    {
        var forA = _repository.GetUserGameClosestAchievements(UserA, ShareGame).Select(a => a.Apiname).ToList();
        var forB = _repository.GetUserGameClosestAchievements(UserB, ShareGame).Select(a => a.Apiname).ToList();

        Assert.Equal(new[] { "a2", "a3", "a4" }, forA);
        Assert.Equal(new[] { "a1", "a3", "a4" }, forB);
        Assert.Contains("a3", forA);
        Assert.Contains("a3", forB);
    }

    [Fact]
    public void AllGamesClosest_IncludesBothLocked_PerProfile()
    {
        var forA = _repository.GetUserClosestAchievements(UserA, 50, 0).Select(a => a.Apiname).ToList();
        var forB = _repository.GetUserClosestAchievements(UserB, 50, 0).Select(a => a.Apiname).ToList();

        Assert.Equal(new[] { "a2", "a3", "a4" }, forA);
        Assert.Equal(new[] { "a1", "a3", "a4" }, forB);
    }

    [Fact]
    public async Task MostCommon_CompletedGame_NeverAppears()
    {
        Assert.Empty(_repository.GetUserGameClosestAchievements(UserA, CompletedGame));
        Assert.DoesNotContain(_repository.GetUserClosestAchievements(UserA, 50, 0), a => a.AppID == CompletedGame);

        var page = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, ExcludeCompletedGames = true, Sort = AchievementSort.GlobalRateDesc, Page = 1, Count = 50 });
        Assert.Equal(new[] { "a2", "a3", "a4" }, page.Items.Select(a => a.Apiname).ToArray());
        Assert.DoesNotContain(page.Items, a => a.AppID == CompletedGame);
        Assert.Equal(6, page.TotalAchievements);
        Assert.Equal(3, page.EarnedCount);

        var scoped = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { AppId = CompletedGame, LockedOnly = true, ExcludeCompletedGames = true, Sort = AchievementSort.GlobalRateDesc, Page = 1, Count = 50 });
        Assert.Empty(scoped.Items);
        Assert.Equal(0, scoped.TotalCount);
        Assert.Equal(2, scoped.TotalAchievements);
    }

    [Fact]
    public void Rarest_IncludesLocked_OrderedLowestFirst_ExcludesUnknownRate()
    {
        var forA = _repository.GetUserRarestAchievements(UserA, 1, 50).Select(a => a.Apiname).ToList();
        var forB = _repository.GetUserRarestAchievements(UserB, 1, 50).Select(a => a.Apiname).ToList();

        Assert.Equal(new[] { "a3", "a2" }, forA);
        Assert.Equal(new[] { "a3", "a1" }, forB);
    }

    [Fact]
    public void LatestUnlocks_ReturnsOnlyOwnUnlocks_NewestFirst()
    {
        var forA = _repository.GetUserLatestAchievements(UserA, 1, 50).ToList();
        var forB = _repository.GetUserLatestAchievements(UserB, 1, 50).ToList();

        Assert.Equal(new[] { "c2", "c1", "a1" }, forA.Select(a => a.Apiname).ToArray());
        Assert.Equal(new DateTime(2026, 1, 2, 10, 0, 0), forA.Single(a => a.Apiname == "a1").UnlockTime);
        Assert.All(forA, a => Assert.True(a.Unlocked));

        Assert.Single(forB);
        Assert.Equal("a2", forB[0].Apiname);
        Assert.Equal(new DateTime(2026, 1, 3, 10, 0, 0), forB[0].UnlockTime);
    }

    [Fact]
    public void AllAchievements_EachProfileSeesOwnRows_UnlockedOnlyTheirOwn()
    {
        var forA = _repository.GetUserAchievementComposites(UserA).ToList();
        var forB = _repository.GetUserAchievementComposites(UserB).ToList();

        Assert.Equal(4, forA.Count(a => a.AppID == ShareGame));
        Assert.Equal(1, forA.Count(a => a.AppID == ShareGame && a.Unlocked));
        Assert.Equal(4, forB.Count(a => a.AppID == ShareGame));
        Assert.Single(forB, a => a.Unlocked);
        Assert.Equal("a2", forB.Single(a => a.Unlocked).Apiname);
        Assert.Contains(forA, a => a.Apiname == "a1" && a.Unlocked);
        Assert.Contains(forA, a => a.Apiname == "a2" && !a.Unlocked);
    }

    [Fact]
    public void AchievementComposite_CarriesGameGlobalStatsLink()
    {
        var game = _context.Games.Single(g => g.AppID == ShareGame);
        game.GlobalStatsLink = "https://steamcommunity.com/stats/10/achievements";
        _context.SaveChanges();

        var composite = _repository.GetUserAchievementComposites(UserA).First(a => a.AppID == ShareGame);
        Assert.Equal("https://steamcommunity.com/stats/10/achievements", composite.GlobalStatsLink);
    }

    [Fact]
    public void SwitchingBackAndForth_KeepsCorrectLockedLists()
    {
        Assert.Contains("a3", _repository.GetUserGameClosestAchievements(UserA, ShareGame).Select(a => a.Apiname));
        Assert.Contains("a3", _repository.GetUserGameClosestAchievements(UserB, ShareGame).Select(a => a.Apiname));
        Assert.Equal(new[] { "a2", "a3", "a4" }, _repository.GetUserGameClosestAchievements(UserA, ShareGame).Select(a => a.Apiname).ToArray());
    }

    [Fact]
    public void Counts_CompletedAndTotal_ArePerProfile()
    {
        Assert.Equal(3, _repository.GetUserCompletedAchievementsCount(UserA));
        Assert.Equal(1, _repository.GetUserCompletedAchievementsCount(UserB));
        Assert.Equal(6, _repository.GetUserTotalAchievementsCount(UserA));
        Assert.Equal(4, _repository.GetUserTotalAchievementsCount(UserB));
        Assert.Equal(3, _repository.GetUserGamesCount(UserA));
        Assert.Equal(1, _repository.GetUserGamesCount(UserB));
    }

    [Fact]
    public void CompletedCount_CountsAllUnlocks_DirectlyByUser()
    {
        _context.Achievements.Add(MakeAchievement("30", "x1", 10f));
        _context.UserAchievements.Add(MakeUnlock(UserA, "30", "x1", new DateTime(2026, 3, 1, 10, 0, 0)));
        _context.UserGames.Single(g => g.UserId == UserA && g.AppID == "30").StatsLink = null;
        _context.SaveChanges();

        Assert.Equal(4, _repository.GetUserCompletedAchievementsCount(UserA));
        Assert.Equal(1, _repository.GetUserCompletedAchievementsCount(UserB));
    }

    [Fact]
    public void PlayedSinceSyncQueue_QueuesNeverSyncedAndPlayed_ExcludesFailedAndRecentlySynced()
    {
        var now = DateTime.Now;
        var syncedLongAgo = now.AddDays(-2);
        var syncedRecently = now.AddMinutes(-30);
        var resyncInterval = TimeSpan.FromDays(1);

        _context.Games.Add(new GameEntity { AppID = "40", Name = "No Stats Game", Logo = "logo40", StoreLink = "store/40" });

        // Played after its last successful sync -> queued.
        var played = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        played.LastSyncedAt = syncedLongAgo;
        played.LastPlayedAt = syncedLongAgo.AddHours(4);

        // Synced within the resync interval -> not queued even though it was played.
        var fresh = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == CompletedGame);
        fresh.LastSyncedAt = syncedRecently;
        fresh.LastPlayedAt = syncedRecently.AddMinutes(1);

        // Never synced -> queued.
        var neverSynced = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == "30");
        neverSynced.SyncStatus = GameSyncStatus.NotSynced;

        // Failed games are left alone by the automatic refresh.
        var failed = _context.UserGames.Single(g => g.UserId == UserB && g.AppID == ShareGame);
        failed.SyncStatus = GameSyncStatus.Failed;
        failed.LastSyncedAt = syncedLongAgo;
        failed.LastPlayedAt = syncedLongAgo.AddHours(9);

        // Games without a stats page can never be synced.
        var noStats = MakeUserGame(UserB, "40");
        noStats.StatsLink = null;
        _context.UserGames.Add(noStats);

        _context.SaveChanges();

        var queued = _repository.GetPlayedSinceSyncToQueue(UserA, resyncInterval).Select(g => g.AppID).ToList();
        Assert.Equal(new[] { ShareGame, "30" }, queued);

        Assert.Empty(_repository.GetPlayedSinceSyncToQueue(UserB, resyncInterval));
    }

    [Fact]
    public void RecentlyPlayed_OrdersByRealDate_AndCarriesNextAchievement()
    {
        var now = DateTime.Now;
        var shared = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        shared.LastPlayedAt = now.AddDays(-1);
        shared.HoursLast2Weeks = "1.5";
        shared.HoursOnRecord = "12";
        _context.SaveChanges();

        var games = _repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14));

        var game = Assert.Single(games);
        Assert.Equal(ShareGame, game.AppID);
        Assert.Equal(PlayDateSource.Steam, game.PlayDateSource);
        Assert.Equal(now.AddDays(-1).Date, game.LastPlayedAt!.Value.Date);
        Assert.Null(game.PlayDetectedAt);
        Assert.Equal(1, game.EarnedCount);
        Assert.Equal(4, game.TotalCount);

        Assert.Equal(new[] { "a2", "a3" }, game.NextAchievements.Select(a => a.Apiname).ToArray());
        Assert.Equal(30f, game.NextAchievements[0].Percent);
    }

    [Fact]
    public void RecentlyPlayed_UndatedTwoWeekPlaytime_IsLabelledAsFallback()
    {
        var shared = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        shared.LastPlayedAt = null;
        shared.PlayDetectedAt = null;
        shared.HoursLast2Weeks = "3.4";
        _context.SaveChanges();

        var game = Assert.Single(_repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14)));

        Assert.Equal(PlayDateSource.TwoWeekPlaytime, game.PlayDateSource);
        Assert.Null(game.LastPlayedAt);
        Assert.Equal("3.4", game.HoursLast2Weeks);
    }

    [Fact]
    public void RecentlyPlayed_DetectedPlayWithoutDate_IsLabelledAsDetection()
    {
        var shared = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        shared.LastPlayedAt = null;
        shared.HoursLast2Weeks = "0";
        shared.PlayDetectedAt = DateTime.Now.AddHours(-2);
        _context.SaveChanges();

        var game = Assert.Single(_repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14)));

        Assert.Equal(PlayDateSource.Detected, game.PlayDateSource);
        Assert.Null(game.LastPlayedAt);
        Assert.NotNull(game.PlayDetectedAt);
    }

    [Fact]
    public void RecentlyPlayed_IgnoresStaleDatesAndUnplayedGames()
    {
        var now = DateTime.Now;

        var shared = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        shared.LastPlayedAt = now.AddMonths(-3);
        shared.HoursLast2Weeks = null;
        shared.PlayDetectedAt = null;

        var done = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == CompletedGame);
        done.LastPlayedAt = now.AddDays(-1);
        done.HoursLast2Weeks = null;

        _context.SaveChanges();

        var game = Assert.Single(_repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14)));
        Assert.Equal(CompletedGame, game.AppID);
        Assert.Empty(game.NextAchievements);
    }

    [Fact]
    public void RecentlyPlayed_IsPerProfile_AndRespectsTheLimit()
    {
        var now = DateTime.Now;
        var shared = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        shared.LastPlayedAt = now.AddHours(-1);
        var done = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == CompletedGame);
        done.LastPlayedAt = now.AddHours(-2);
        _context.SaveChanges();

        var mine = _repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14));
        Assert.Equal(new[] { ShareGame, CompletedGame }, mine.Select(g => g.AppID).ToArray());

        Assert.Empty(_repository.GetUserRecentlyPlayedGames(UserB, 6, TimeSpan.FromDays(14)));
        Assert.Single(_repository.GetUserRecentlyPlayedGames(UserA, 1, TimeSpan.FromDays(14)));
    }

    [Fact]
    public void RecentlyPlayed_SkipsGamesWithoutAchievements()
    {
        var now = DateTime.Now;
        var empty = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == "30");
        empty.LastPlayedAt = now.AddMinutes(-5);
        _context.SaveChanges();

        Assert.Empty(_repository.GetUserRecentlyPlayedGames(UserA, 6, TimeSpan.FromDays(14)));
    }

    [Fact]
    public void AutoUpdateClaim_IsExclusive_AndExpiresAfterTheInterval()
    {
        var throttle = new RefreshThrottle(TimeSpan.FromHours(1), TimeSpan.FromMinutes(10));
        var now = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(throttle.TryClaim(UserA, now));

        // A second visit inside the interval does not start another refresh.
        Assert.False(throttle.TryClaim(UserA, now.AddMinutes(5)));
        Assert.False(throttle.TryClaim(UserA, now.AddMinutes(59)));

        // Another profile is throttled independently.
        Assert.True(throttle.TryClaim(UserB, now));

        // A manual refresh keeps the next visits read-only.
        throttle.MarkRefreshed(UserB, now.AddMinutes(30));
        Assert.False(throttle.TryClaim(UserB, now.AddMinutes(60)));

        // Once the interval passed the profile can be refreshed again.
        Assert.True(throttle.TryClaim(UserA, now.AddHours(1)));

        // A transient failure becomes eligible after the retry delay, not the full interval.
        throttle.ReleaseAfterFailure(UserA, now.AddHours(1));
        Assert.False(throttle.TryClaim(UserA, now.AddHours(1).AddMinutes(9)));
        Assert.True(throttle.TryClaim(UserA, now.AddHours(1).AddMinutes(10)));
    }

    [Fact]
    public void LastSyncedAt_ReturnsLatestSuccessfulSync_OrNullWhenNothingWasSynced()
    {
        Assert.Null(_repository.GetUserLastSyncedAt(UserA));

        var first = new DateTime(2026, 12, 10, 10, 0, 0);
        var latest = new DateTime(2026, 12, 14, 10, 0, 0);

        _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame).LastSyncedAt = first;
        _context.UserGames.Single(g => g.UserId == UserA && g.AppID == CompletedGame).LastSyncedAt = latest;
        _context.SaveChanges();

        Assert.Equal(latest, _repository.GetUserLastSyncedAt(UserA));
        Assert.Null(_repository.GetUserLastSyncedAt(UserB));
        Assert.Null(_repository.GetUserLastSyncedAt("76561198000000009"));
    }

    [Fact]
    public void KnownSteamIds_AndGamesAwaitingSync_RebuildQueueInputsAfterRestart()
    {
        _repository.SetGameSyncStatus(UserA, ShareGame, GameSyncStatus.Syncing, null);
        _repository.SetGameSyncStatus(UserA, "30", GameSyncStatus.NotSynced, null);
        _repository.SetGameSyncStatus(UserB, ShareGame, GameSyncStatus.Failed, "Unavailable");

        Assert.Equal(new[] { UserA, UserB }, _repository.GetKnownSteamIds().OrderBy(id => id));
        Assert.Equal(new[] { "30" }, _repository.GetGamesAwaitingSync(UserA).Select(g => g.AppID));
        Assert.Equal((0, 1), _repository.GetGamesAwaitingSyncCounts(UserA));

        _repository.ResetInterruptedSyncs();
        _repository.Refresh();

        Assert.Equal(new[] { "30", ShareGame }, _repository.GetGamesAwaitingSync(UserA).Select(g => g.AppID));
        Assert.Equal((1, 1), _repository.GetGamesAwaitingSyncCounts(UserA));
        Assert.Equal((1, 0), _repository.GetGamesAwaitingSyncCounts(UserB));

        _context.UserGames.Single(g => g.UserId == UserA && g.AppID == "30").StatsLink = null;
        _context.SaveChanges();

        Assert.Equal(ShareGame, Assert.Single(_repository.GetGamesAwaitingSync(UserA)).AppID);
        Assert.Equal((1, 0), _repository.GetGamesAwaitingSyncCounts(UserA));

        _repository.SetGameSyncStatus(UserA, ShareGame, GameSyncStatus.Synced, null);

        Assert.Empty(_repository.GetGamesAwaitingSync(UserA));
        Assert.Equal((1, 0), _repository.GetGamesAwaitingSyncCounts(UserB));
    }

    [Fact]
    public async Task UnknownRate_KeepsSentinel_WhileRealZeroRemainsZero()
    {
        var composites = _repository.GetUserAchievementComposites(UserA).ToList();
        Assert.Contains(composites, a => a.Apiname == "a3" && a.Percent == 0f);
        Assert.Contains(composites, a => a.Apiname == "a4" && a.Percent == -1f);

        var rarest = _repository.GetUserRarestAchievements(UserA, 1, 50).ToList();
        Assert.DoesNotContain(rarest, a => a.Percent == -1f);
        Assert.Contains(rarest, a => a.Apiname == "a3");

        var easiest = await _repository.GetPagedUserEasiestGamesToCompleteAsync(UserA, 1, 50);
        var gameA = Assert.Single(easiest.Items, g => g.AppID == ShareGame);
        // -1 (unknown) currently included; pinned.
        Assert.Equal(-1f, gameA.LowestAchievementPercentage);
        Assert.Equal((50f + 30f + 0f - 1f) / 4f, gameA.AverageAchievementsPercentage);
    }

    [Fact]
    public async Task AchievementsPage_LockedAllGames_SearchSortAndCounts()
    {
        var page = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, Sort = AchievementSort.GlobalRateDesc, Page = 1, Count = 50 });

        Assert.Equal(new[] { "a2", "a3", "a4" }, page.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(3, page.EarnedCount);
        Assert.Equal(6, page.TotalAchievements);

        var searched = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, Sort = AchievementSort.GlobalRateDesc, Search = "description a2", Page = 1, Count = 50 });

        Assert.Equal(new[] { "a2" }, searched.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(1, searched.TotalCount);
        Assert.Equal(6, searched.TotalAchievements);
    }

    [Fact]
    public async Task AchievementsPage_RarestAsc_UnknownRateLast()
    {
        var page = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, Sort = AchievementSort.GlobalRateAsc, Page = 1, Count = 50 });

        Assert.Equal(new[] { "a3", "a2", "a4" }, page.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(-1f, page.Items.Last().Percent);
    }

    [Fact]
    public async Task AchievementsPage_UnlockedNewestFirst_AndPerGameCounts()
    {
        var unlocked = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = false, Sort = AchievementSort.NewestFirst, Page = 1, Count = 50 });

        Assert.Equal(new[] { "c2", "c1", "a1" }, unlocked.Items.Select(a => a.Apiname).ToArray());

        var game = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { AppId = ShareGame, LockedOnly = true, Sort = AchievementSort.GlobalRateDesc, Page = 1, Count = 50 });

        Assert.Equal(new[] { "a2", "a3", "a4" }, game.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(1, game.EarnedCount);
        Assert.Equal(4, game.TotalAchievements);
        Assert.Equal(3, game.TotalCount);
    }

    [Fact]
    public async Task AchievementsPage_PagingIsStable()
    {
        var first = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, Sort = AchievementSort.GlobalRateDesc, Page = 1, Count = 2 });
        var second = await _repository.GetUserAchievementsPageAsync(UserA,
            new AchievementsQuery { LockedOnly = true, Sort = AchievementSort.GlobalRateDesc, Page = 2, Count = 2 });

        Assert.Equal(new[] { "a2", "a3" }, first.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(new[] { "a4" }, second.Items.Select(a => a.Apiname).ToArray());
        Assert.Equal(3, second.TotalCount);
    }

    [Fact]
    public async Task GameDetails_GameWithoutStatsStillShowsUpWithoutAchievementControls()
    {
        _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame).StatsLink = null;
        await _context.SaveChangesAsync();

        var details = Assert.IsType<GameDetails>(await _repository.GetUserGameDetailsAsync(UserA, ShareGame));
        Assert.Equal(0, details.TotalCount);
        Assert.Equal(0, details.EarnedCount);
        Assert.Equal(4, (await _repository.GetUserGameDetailsAsync(UserB, ShareGame))?.TotalCount);
    }

    [Fact]
    public async Task GameDetails_UsesOnlyTheOwnersProgressAndSteamPlayDate()
    {
        var game = _context.UserGames.Single(g => g.UserId == UserA && g.AppID == ShareGame);
        game.HoursOnRecord = "12.5";
        game.LastPlayedAt = null;
        game.PlayDetectedAt = new DateTime(2026, 2, 1);
        await _context.SaveChangesAsync();

        var details = Assert.IsType<GameDetails>(await _repository.GetUserGameDetailsAsync(UserA, ShareGame));
        Assert.Equal(12.5, details.HoursPlayed);
        Assert.Null(details.LastPlayedAt);
        Assert.Equal(1, details.EarnedCount);
        Assert.Equal(4, details.TotalCount);
        Assert.Null(await _repository.GetUserGameDetailsAsync(UserB, CompletedGame));
    }

    [Fact]
    public void AchievementGames_IncludesCompletedWithCounts()
    {
        var games = _repository.GetUserAchievementGames(UserA).ToList();

        Assert.Equal(2, games.Count);
        var shared = Assert.Single(games, g => g.AppID == ShareGame);
        Assert.Equal(1, shared.EarnedCount);
        Assert.Equal(4, shared.TotalCount);
        Assert.False(shared.IsCompleted);

        var done = Assert.Single(games, g => g.AppID == CompletedGame);
        Assert.True(done.IsCompleted);
        Assert.Equal(2, done.EarnedCount);
    }

    [Fact]
    public async Task CompletedGames_OnlyFullyUnlockedGame_Listed()
    {
        var completed = await _repository.GetPagedUserCompletedGamesAsync(UserA, 10, 0);

        Assert.Equal(1, completed.TotalCount);
        var item = Assert.Single(completed.Items);
        Assert.Equal(CompletedGame, item.Game.AppID);
        Assert.Equal(2, item.Achievements.Count());
        Assert.Equal(new DateTime(2026, 2, 2, 10, 0, 0), item.CompletedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("99999999999999999999")]
    public async Task GameCover_InvalidAppId_ReturnsNullWithoutLookup(string? appId)
    {
        var client = new StubSteamApiClient(_ => "{}");
        var service = new GameCoverService(client);

        Assert.Null(await service.GetCoverUrlAsync(appId));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task GameCover_ValidResponse_ReturnsSteamAsset_AndCaches()
    {
        var client = new StubSteamApiClient(_ =>
            """{"10":{"success":true,"data":{"header_image":"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10/header.jpg"}}}""");
        var service = new GameCoverService(client);

        var first = await service.GetCoverUrlAsync("10");
        var second = await service.GetCoverUrlAsync("10");

        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10/header.jpg", first);
        Assert.Equal(first, second);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task GameCover_NotFound_AndBadHost_ReturnNull()
    {
        var notFound = new GameCoverService(new StubSteamApiClient(_ => """{"10":{"success":false}}"""));
        Assert.Null(await notFound.GetCoverUrlAsync("10"));

        var badHost = new GameCoverService(new StubSteamApiClient(_ =>
            """{"10":{"success":true,"data":{"header_image":"https://example.com/header.jpg"}}}"""));
        Assert.Null(await badHost.GetCoverUrlAsync("10"));

        var empty = new GameCoverService(new StubSteamApiClient(_ => ""));
        Assert.Null(await empty.GetCoverUrlAsync("10"));
    }

    [Fact]
    public async Task GameCover_ConcurrentCalls_ShareOneLookup()
    {
        var client = new StubSteamApiClient(_ =>
        {
            Thread.Sleep(100);
            return """{"10":{"success":true,"data":{"header_image":"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10/header.jpg"}}}""";
        });
        var service = new GameCoverService(client);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.GetCoverUrlAsync("10")));

        Assert.All(results, url => Assert.NotNull(url));
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task GameCover_SlowLookup_TimesOutPromptly()
    {
        var client = new StubSteamApiClient(_ =>
        {
            Thread.Sleep(8000);
            return """{"10":{"success":true,"data":{"header_image":"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10/header.jpg"}}}""";
        });
        var service = new GameCoverService(client);

        var stopwatch = Stopwatch.StartNew();
        var result = await service.GetCoverUrlAsync("10");
        stopwatch.Stop();

        Assert.Null(result);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(7), $"Took {stopwatch.Elapsed}");
    }

    private sealed class StubSteamApiClient(Func<string, string> handler) : ISteamApiClientService
    {
        public int Calls;

        public Task<IEnumerable<Game>> GetOwnedGamesAsync(string steamId, string steamApiKey) =>
            Task.FromResult(Enumerable.Empty<Game>());

        public Task<PlayerSummary?> GetPlayerSummaryAsync(string steamId, string steamApiKey) =>
            Task.FromResult<PlayerSummary?>(null);

        public string? LastOwnedGamesSample => null;

        public Task<string> SendGetRequest(string requestUrl) => SendGetRequest(requestUrl, CancellationToken.None);

        public async Task<string> SendGetRequest(string requestUrl, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            var result = await Task.Run(() => handler(requestUrl), cancellationToken);
            return result;
        }
    }

    private void Seed()
    {
        _context.Users.AddRange(
            MakeUser(UserA, "Player A"),
            MakeUser(UserB, "Player B"));

        _context.Games.AddRange(
            new GameEntity { AppID = ShareGame, Name = "Shared Game", Logo = "logo10", StoreLink = "store/10" },
            new GameEntity { AppID = CompletedGame, Name = "Done Game", Logo = "logo20", StoreLink = "store/20" },
            new GameEntity { AppID = "30", Name = "Empty Game", Logo = "logo30", StoreLink = "store/30" });

        _context.Achievements.AddRange(
            MakeAchievement(ShareGame, "a1", 50f),
            MakeAchievement(ShareGame, "a2", 30f),
            MakeAchievement(ShareGame, "a3", 0f),
            MakeAchievement(ShareGame, "a4", -1f),
            MakeAchievement(CompletedGame, "c1", 80f),
            MakeAchievement(CompletedGame, "c2", 60f));

        _context.UserGames.AddRange(
            MakeUserGame(UserA, ShareGame),
            MakeUserGame(UserB, ShareGame),
            MakeUserGame(UserA, CompletedGame),
            MakeUserGame(UserA, "30"));

        _context.UserAchievements.AddRange(
            MakeUnlock(UserA, ShareGame, "a1", new DateTime(2026, 1, 2, 10, 0, 0)),
            MakeUnlock(UserB, ShareGame, "a2", new DateTime(2026, 1, 3, 10, 0, 0)),
            MakeUnlock(UserA, CompletedGame, "c1", new DateTime(2026, 2, 1, 10, 0, 0)),
            MakeUnlock(UserA, CompletedGame, "c2", new DateTime(2026, 2, 2, 10, 0, 0)));

        _context.SaveChanges();
    }

    private static UserEntity MakeUser(string steamId64, string name) => new()
    {
        SteamID64 = steamId64,
        SteamID = name,
        OnlineState = "online",
        StateMessage = "",
        PrivacyState = "public",
        AvatarIcon = "icon",
        AvatarMedium = "medium",
        AvatarFull = "full",
        TradeBanState = "None",
        CustomURL = "",
        Headline = "",
        Location = "",
        Realname = name,
        Summary = ""
    };

    private static AchievementEntity MakeAchievement(string appId, string apiname, float percent) => new()
    {
        AppID = appId,
        Apiname = apiname,
        Name = apiname,
        Description = $"Description {apiname}",
        IconClosed = $"closed-{apiname}",
        IconOpen = $"open-{apiname}",
        Percent = percent
    };

    private static UserGameEntity MakeUserGame(string userId, string appId) => new()
    {
        UserId = userId,
        AppID = appId,
        StatsLink = $"https://steamcommunity.com/stats/{appId}/achievements",
        SyncStatus = GameSyncStatus.Synced
    };

    private static UserAchievementEntity MakeUnlock(string userId, string appId, string apiname, DateTime unlockTime) => new()
    {
        UserId = userId,
        AppID = appId,
        Apiname = apiname,
        UnlockTime = unlockTime
    };
}
