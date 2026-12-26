using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Sav.Common.Interfaces;
using Sav.Common.Logs;
using Sav.Common.Models;
using Sav.Common.Models.DTOs;
using Sav.Infrastructure;
using Sav.Infrastructure.Entities;

namespace Sav.Common.Repositories
{
    public class UserEntityRepository : EntityRepository<UserEntity>, IUserEntityRepository
    {
        private const int NextAchievementsPerGame = 3;

        private readonly IMapper _mapper;

        public UserEntityRepository(IMapper mapper) : base()
        {
            _mapper = mapper;
        }

        public UserEntityRepository(IMapper mapper, SteamContext context) : base(context)
        {
            _mapper = mapper;
        }

        public override void AddOrUpdate(UserEntity entity)
        {
            var existing = _context.Users.Find(entity.SteamID64);
            if (existing is null)
            {
                Add(entity);
                return;
            }

            // Steam profile updates must preserve local timestamps.
            var entry = _context.Entry(existing);
            entry.CurrentValues.SetValues(entity);
            entry.Property(u => u.LastAutoUpdateUtc).IsModified = false;
            entry.Property(u => u.Inserted).IsModified = false;
            existing.Updated = DateTime.Now;
            _context.SaveChanges();
        }

        public IReadOnlyList<string> GetKnownSteamIds() => _context.Users
            .AsNoTracking()
            .Select(u => u.SteamID64)
            .ToList();

        public DateTime? GetUserLastSyncedAt(string userId)
        {
            Log.Logger.Information("Getting last sync time for user {UserId}", userId);
            var lastSynced = _context.UserGames
                .AsNoTracking()
                .Where(ug => ug.UserId == userId && ug.LastSyncedAt != null)
                .OrderByDescending(ug => ug.LastSyncedAt)
                .Select(ug => ug.LastSyncedAt)
                .FirstOrDefault();

            // SQLite hands the value back without a kind. It was written with DateTime.Now on this
            // host, so marking it local makes the JSON carry an offset and the browser show the
            // real age instead of treating the timestamp as the visitor's own local time.
            return lastSynced is null ? null : DateTime.SpecifyKind(lastSynced.Value, DateTimeKind.Local);
        }

        public DateTime? GetMaxLastPlayedAt(string userId)
        {
            var lastPlayed = _context.UserGames
                .AsNoTracking()
                .Where(ug => ug.UserId == userId && ug.LastPlayedAt != null)
                .Max(ug => ug.LastPlayedAt);

            return lastPlayed is null ? null : DateTime.SpecifyKind(lastPlayed.Value, DateTimeKind.Local);
        }

        private IQueryable<UserGameEntity> GamesAwaitingSync(string userId) => _context.UserGames.AsNoTracking()
            .Where(g => g.UserId == userId && !string.IsNullOrEmpty(g.StatsLink))
            .Where(g => g.SyncStatus == GameSyncStatus.Failed || g.SyncStatus == GameSyncStatus.NotSynced);

        public (int Failed, int NotSynced) GetGamesAwaitingSyncCounts(string userId)
        {
            var counts = GamesAwaitingSync(userId).GroupBy(g => g.SyncStatus)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .ToDictionary(row => row.Status, row => row.Count);
            return (counts.GetValueOrDefault(GameSyncStatus.Failed), counts.GetValueOrDefault(GameSyncStatus.NotSynced));
        }

        public IReadOnlyList<UserGameEntity> GetGamesAwaitingSync(string userId) => GamesAwaitingSync(userId)
            .OrderByDescending(g => g.SyncStatus == GameSyncStatus.NotSynced)
            .ThenByDescending(g => g.LastPlayedAt)
            .ToList();

        public IEnumerable<UserGameEntity> GetGamesToQueue(string userId, TimeSpan resyncInterval, TimeSpan failedSyncRetryInterval)
        {
            var resyncCutoff = DateTime.Now - resyncInterval;
            var retryCutoff = DateTime.Now - failedSyncRetryInterval;

            Log.Logger.Information("Getting games to queue for user {UserId}", userId);

            // A game is queued when it was never synced, when the last attempt failed, or when it was played
            // after the last successful sync - the latter at most once per resync interval. The retry cutoff
            // keeps a game from being queued again while its previous attempt is still recent.
            var userGames = _context.UserGames
                .Where(ug => ug.UserId == userId && !string.IsNullOrEmpty(ug.StatsLink))
                .Where(ug => ug.SyncStatus != GameSyncStatus.Syncing)
                .Where(ug => ug.LastSyncAttemptedAt == null || ug.LastSyncAttemptedAt < retryCutoff);

            return userGames
                .Where(ug => ug.LastSyncedAt == null
                    || ug.SyncStatus == GameSyncStatus.Failed
                    || (ug.LastSyncedAt < resyncCutoff
                        && ((ug.LastPlayedAt != null && ug.LastPlayedAt > ug.LastSyncedAt)
                            || (ug.PlayDetectedAt != null && ug.PlayDetectedAt > ug.LastSyncedAt))))
                .OrderByDescending(ug => ug.PlayDetectedAt ?? ug.LastPlayedAt)
                .AsEnumerable();
        }

        public IEnumerable<UserGameEntity> GetPlayedSinceSyncToQueue(string userId, TimeSpan resyncInterval)
        {
            var resyncCutoff = DateTime.Now - resyncInterval;

            Log.Logger.Information("Getting games played since sync for user {UserId}", userId);

            // Used by the automatic web refresh: only never-synced games and games played after
            // their last successful sync are queued. Games that already failed stay visible as
            // failed instead of being retried on every visit.
            var userGames = _context.UserGames
                .Where(ug => ug.UserId == userId && !string.IsNullOrEmpty(ug.StatsLink))
                .Where(ug => ug.SyncStatus != GameSyncStatus.Syncing && ug.SyncStatus != GameSyncStatus.Failed);

            return userGames
                .Where(ug => ug.LastSyncedAt == null
                    || (ug.LastSyncedAt < resyncCutoff
                        && ((ug.LastPlayedAt != null && ug.LastPlayedAt > ug.LastSyncedAt)
                            || (ug.PlayDetectedAt != null && ug.PlayDetectedAt > ug.LastSyncedAt))))
                .OrderByDescending(ug => ug.PlayDetectedAt ?? ug.LastPlayedAt)
                .AsEnumerable();
        }

        public async Task<GameSyncStatusPageDto> GetGameSyncStatusAsync(string userId, int page, int count, string? search, string? status)
        {
            Log.Logger.Information("Getting game sync status for user {UserId}", userId);

            page = Math.Max(1, page);
            count = Math.Clamp(count, 1, 200);

            var userGames = _context.UserGames.Where(ug => ug.UserId == userId);

            var syncedCount = await userGames.CountAsync(ug => ug.SyncStatus == GameSyncStatus.Synced);
            var failedCount = await userGames.CountAsync(ug => ug.SyncStatus == GameSyncStatus.Failed);
            var syncingCount = await userGames.CountAsync(ug => ug.SyncStatus == GameSyncStatus.Syncing);
            var notSyncedCount = await userGames.CountAsync(ug => ug.SyncStatus == GameSyncStatus.NotSynced);

            var gamesQuery = ApplySyncStatusFilter(userGames, status);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var pattern = $"%{search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
                gamesQuery = gamesQuery.Where(ug => EF.Functions.Like(ug.Game.Name, pattern, "\\"));
            }

            var totalCount = await gamesQuery.CountAsync();

            var items = await gamesQuery
                .OrderBy(ug => ug.SyncStatus == GameSyncStatus.NotSynced ? 1 : 0)
                .ThenByDescending(ug => ug.LastSyncedAt)
                .ThenBy(ug => ug.Game.Name)
                .Skip((page - 1) * count)
                .Take(count)
                .Select(ug => new GameSyncStatusDto
                {
                    AppId = ug.AppID,
                    Name = ug.Game.Name,
                    Status = ug.SyncStatus,
                    LastSyncedAt = ug.LastSyncedAt,
                    Error = ug.LastSyncError,
                })
                .ToListAsync();

            return new GameSyncStatusPageDto
            {
                Page = page,
                Count = count,
                TotalCount = totalCount,
                SyncedCount = syncedCount,
                FailedCount = failedCount,
                SyncingCount = syncingCount,
                NotSyncedCount = notSyncedCount,
                Items = items,
            };
        }

        public void SetGameSyncStatus(string userId, string appId, GameSyncStatus status, string? error)
        {
            var userGame = _context.UserGames.FirstOrDefault(ug => ug.UserId == userId && ug.AppID == appId);
            if (userGame is null)
                return;

            userGame.SyncStatus = status;
            userGame.LastSyncError = error;
            userGame.Updated = DateTime.Now;
            userGame.LastSyncAttemptedAt = userGame.Updated;

            if (status == GameSyncStatus.Synced)
                userGame.LastSyncedAt = userGame.Updated;

            _context.SaveChanges();
        }

        public void ResetInterruptedSyncs()
        {
            var interrupted = _context.UserGames.Where(ug => ug.SyncStatus == GameSyncStatus.Syncing).ToList();
            if (interrupted.Count == 0)
                return;

            foreach (var userGame in interrupted)
            {
                userGame.SyncStatus = GameSyncStatus.Failed;
                userGame.LastSyncError = "The sync was interrupted before it finished.";
                userGame.Updated = DateTime.Now;
            }

            _context.SaveChanges();
            Log.Logger.Warning("Marked {Count} interrupted game syncs as failed", interrupted.Count);
        }

        private static IQueryable<UserGameEntity> ApplySyncStatusFilter(IQueryable<UserGameEntity> query, string? status)
        {
            if (Enum.TryParse<GameSyncStatus>(status, true, out var parsedStatus) && Enum.IsDefined(parsedStatus))
                return query.Where(ug => ug.SyncStatus == parsedStatus);

            return query;
        }

        private IQueryable<GameEntity> GetUserGamesQueryable(string userId, bool haveAchievements = false)
        {
            Log.Logger.Information("Getting games for user {UserId}", userId);
            return _context.UserGames.Where(ug => ug.UserId == userId && (!haveAchievements ||
            (!string.IsNullOrEmpty(ug.StatsLink) && ug.Game.Achievements.Any()))).Select(ug => ug.Game).AsQueryable();
        }

        private IQueryable<UserGameEntity> GetUserUserGamesQueryable(string userId, bool haveAchievements = false)
        {
            Log.Logger.Information("Getting user games for user {UserId}", userId);
            return _context.UserGames.Where(ug => ug.UserId == userId && (!haveAchievements ||
            (!string.IsNullOrEmpty(ug.StatsLink) && ug.Game.Achievements.Any()))).AsQueryable();
        }

        public IEnumerable<AchievementComposite> GetUserAchievementComposites(string userId)
        {
            return GetUserAchievementCompositesQueryable(userId).AsEnumerable();
        }

        private IQueryable<AchievementComposite> GetUserAchievementCompositesQueryable(string userId, bool incompleteGamesOnly = false)
        {
            Log.Logger.Information("Getting achievement composites for user {UserId}", userId);
            var userAchievements = _context.UserAchievements.Where(ua => ua.UserId == userId);
            var games = incompleteGamesOnly ? GetUserIncompleteGamesQueryable(userId) : GetUserGamesQueryable(userId, true);
            var entityCompositesQuery = from query in games
                                        from a in query.Achievements
                                        join ua in userAchievements
                                        on new { a.AppID, a.Apiname } equals new { ua.AppID, ua.Apiname } into uaj
                                        from ua in uaj.DefaultIfEmpty()
                                        select new EntityComposite { Game = query, Achievement = a, UserAchievement = ua };
            return entityCompositesQuery.ProjectTo<AchievementComposite>(_mapper.ConfigurationProvider);
        }

        public IEnumerable<AchievementComposite> GetUserLatestAchievements(string userId, int page, int count)
        {
            Log.Logger.Information("Getting latest achievements for user {UserId}, {Page}, {Count}", userId, page, count);
            return GetUserAchievementCompositesQueryable(userId).OrderByDescending(e => e.UnlockTime).Where(e => e.Unlocked).Skip((page - 1) * count).Take(count).ToList();
        }

        public IEnumerable<AchievementComposite> GetUserClosestAchievements(string userId, int take, int skip)
        {
            Log.Logger.Information("Getting most common locked achievements for user {UserId}, {Take}, {Skip}", userId, take, skip);
            return GetUserAchievementCompositesQueryable(userId, incompleteGamesOnly: true).OrderByDescending(e => e.Percent).Where(e => !e.Unlocked).Skip(skip).Take(take).ToList();
        }

        public IEnumerable<AchievementComposite> GetUserGameClosestAchievements(string userId, string appId)
        {
            Log.Logger.Information("Getting most common locked achievements for user {UserId}, {AppId}", userId, appId);
            return GetUserAchievementCompositesQueryable(userId, incompleteGamesOnly: true).Where(ac => ac.AppID == appId && !ac.Unlocked).OrderByDescending(e => e.Percent).ToList();
        }

        public int GetUserCompletedAchievementsCount(string userId)
        {
            Log.Logger.Information("Getting completed achievements count for user {UserId}", userId);
            return _context.UserAchievements.Count(ua => ua.UserId == userId);
        }

        public int GetUserGamesCount(string userId)
        {
            Log.Logger.Information("Getting games count for user {UserId}", userId);
            return _context.UserGames.Count(ug => ug.UserId == userId);
        }

        private IQueryable<GameEntity> GetUserIncompleteGamesQueryable(string userId)
        {
            Log.Logger.Information("Getting incomplete games for user {UserId}", userId);
            return GetUserUserGamesQueryable(userId, true).Where(ug => ug.UserAchievements.Count < ug.Game.Achievements.Count).Select(ug => ug.Game).AsQueryable();
        }

        public IEnumerable<GameEntity> GetUserIncompleteGames(string userId, int take, int skip)
        {
            Log.Logger.Information("Getting incomplete games for user {UserId}, {Take}, {Skip}", userId, take, skip);
            return GetUserIncompleteGamesQueryable(userId).Skip(skip).Take(take).ToList();
        }

        public IEnumerable<AchievementComposite> GetUserRarestAchievements(string userId, int page, int count)
        {
            Log.Logger.Information("Getting rarest achievements for user {UserId}, {Page}, {Count}", userId, page, count);
            return GetUserAchievementCompositesQueryable(userId).OrderBy(e => e.Percent).Where(e => !e.Unlocked && e.Percent != -1).Skip((page - 1) * count).Take(count).ToList();
        }

        public int GetUserTotalAchievementsCount(string userId)
        {
            Log.Logger.Information("Getting total achievements count for user {UserId}", userId);
            return GetUserGamesQueryable(userId).Sum(g => g.Achievements.Count);
        }

        private IQueryable<CompletionGameComposite> GetUserEasiestGamesToCompleteQueryable(string userId)
        {
            Log.Logger.Information("Getting easiest games to complete for user {UserId}", userId);
            return GetUserIncompleteGamesQueryable(userId).Select(g =>
                new CompletionGameComposite
                {
                    AppID = g.AppID,
                    Name = g.Name,
                    GameIcon = g.GameIcon,
                    StoreLink = g.StoreLink,
                    GlobalStatsLink = g.GlobalStatsLink,
                    AverageAchievementsPercentage = g.Achievements.Average(a => a.Percent),
                    LowestAchievementPercentage = g.Achievements.Min(a => a.Percent)
                }).OrderByDescending(cgc => cgc.LowestAchievementPercentage);
        }

        public IEnumerable<CompletionGameComposite> GetUserEasiestGamesToComplete(string userId, int page, int count)
        {
            Log.Logger.Information("Getting easiest games to complete for user {UserId}, {Page}, {Count}", userId, page, count);
            return GetUserEasiestGamesToCompleteQueryable(userId).Skip((page - 1) * count).Take(count).ToList();
        }

        public IReadOnlyList<RecentlyPlayedGame> GetUserRecentlyPlayedGames(string userId, int take, TimeSpan recentlyPlayedWindow)
        {
            Log.Logger.Information("Getting recently played games for user {UserId}, {Take}", userId, take);

            var count = Math.Clamp(take, 1, 20);
            var recentCutoff = DateTime.Now - recentlyPlayedWindow;

            var candidatesQuery = _context.UserGames.AsNoTracking()
                .Where(ug => ug.UserId == userId && !string.IsNullOrEmpty(ug.StatsLink) && ug.Game.Achievements.Any());

            var recentlyPlayed = candidatesQuery
                .Where(ug => (ug.LastPlayedAt != null && ug.LastPlayedAt >= recentCutoff)
                    || (ug.PlayDetectedAt != null && ug.PlayDetectedAt >= recentCutoff)
                    || (ug.HoursLast2Weeks != null && ug.HoursLast2Weeks != string.Empty))
                .Select(ug => new RecentlyPlayedRow
                {
                    AppID = ug.AppID,
                    LastPlayedAt = ug.LastPlayedAt,
                    PlayDetectedAt = ug.PlayDetectedAt,
                    HoursOnRecord = ug.HoursOnRecord,
                    HoursLast2Weeks = ug.HoursLast2Weeks,
                    Name = ug.Game.Name,
                    GameIcon = ug.Game.GameIcon,
                    Logo = ug.Game.Logo,
                    GameLogoSmall = ug.Game.GameLogoSmall,
                    StoreLink = ug.Game.StoreLink,
                    TotalCount = ug.Game.Achievements.Count,
                    EarnedCount = ug.UserAchievements.Count,
                })
                .ToList();

            var picked = recentlyPlayed
                .Select(row => row.ToRecentlyPlayedGame(recentCutoff))
                .Where(row => row.PlayDateSource != PlayDateSource.None)
                .OrderBy(row => row.PlayDateSource == PlayDateSource.Steam ? 0 : 1)
                .ThenByDescending(row => row.LastPlayedAt)
                .ThenByDescending(row => PlaytimeHours.TryParse(row.HoursLast2Weeks, out var hours) ? hours : 0)
                .ThenBy(row => row.Name)
                .Take(count)
                .ToList();

            if (picked.Count == 0)
                return Array.Empty<RecentlyPlayedGame>();

            var appIds = picked.Select(row => row.AppID).ToList();

            var remaining = _context.Achievements.AsNoTracking()
                .Where(a => appIds.Contains(a.AppID) && a.Percent != -1)
                .Where(a => !_context.UserAchievements.Any(ua =>
                    ua.UserId == userId && ua.AppID == a.AppID && ua.Apiname == a.Apiname))
                .OrderByDescending(a => a.Percent)
                .ThenBy(a => a.Name)
                .Select(a => new
                {
                    a.AppID,
                    a.Apiname,
                    a.Name,
                    a.Description,
                    a.IconClosed,
                    a.Percent,
                })
                .ToList();

            var nextByApp = remaining
                .GroupBy(a => a.AppID)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<RemainingAchievement>)group
                        .Take(NextAchievementsPerGame)
                        .Select(a => new RemainingAchievement
                        {
                            Apiname = a.Apiname,
                            Name = a.Name,
                            Description = a.Description,
                            IconClosed = a.IconClosed,
                            Percent = a.Percent,
                        })
                        .ToList());

            foreach (var game in picked)
            {
                if (nextByApp.TryGetValue(game.AppID, out var next))
                    game.NextAchievements = next;
            }

            return picked;
        }

        private sealed class RecentlyPlayedRow
        {
            public string AppID { get; set; } = null!;

            public DateTime? LastPlayedAt { get; set; }

            public DateTime? PlayDetectedAt { get; set; }

            public string? HoursOnRecord { get; set; }

            public string? HoursLast2Weeks { get; set; }

            public string Name { get; set; } = null!;

            public string? GameIcon { get; set; }

            public string? Logo { get; set; }

            public string? GameLogoSmall { get; set; }

            public string? StoreLink { get; set; }

            public int EarnedCount { get; set; }

            public int TotalCount { get; set; }

            public RecentlyPlayedGame ToRecentlyPlayedGame(DateTime recentCutoff)
            {
                var dated = LastPlayedAt != null && LastPlayedAt >= recentCutoff;
                var twoWeek = PlaytimeHours.PlayedInLastTwoWeeks(HoursLast2Weeks);
                var detected = PlayDetectedAt != null && PlayDetectedAt >= recentCutoff;

                var source = dated ? PlayDateSource.Steam
                    : twoWeek ? PlayDateSource.TwoWeekPlaytime
                    : detected ? PlayDateSource.Detected
                    : PlayDateSource.None;

                return new RecentlyPlayedGame
                {
                    AppID = AppID,
                    Name = Name,
                    GameIcon = GameIcon,
                    Logo = Logo,
                    GameLogoSmall = GameLogoSmall,
                    StoreLink = StoreLink,
                    HoursOnRecord = HoursOnRecord,
                    HoursLast2Weeks = HoursLast2Weeks,
                    LastPlayedAt = dated ? Localize(LastPlayedAt) : null,
                    PlayDetectedAt = source == PlayDateSource.Steam ? null : Localize(PlayDetectedAt),
                    PlayDateSource = source,
                    EarnedCount = EarnedCount,
                    TotalCount = TotalCount,
                };
            }
        }

        private static DateTime? Localize(DateTime? value) =>
            value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Local);

        public async Task<PagedResult<CompletionGameComposite>> GetPagedUserEasiestGamesToCompleteAsync(string userId, int page, int count)
        {
            Log.Logger.Information("Getting paged easiest games to complete for user {UserId}, {Page}, {Count}", userId, page, count);
            var pagedResult = new PagedResult<CompletionGameComposite>();
            var queryable = GetUserEasiestGamesToCompleteQueryable(userId);
            pagedResult.Page = page;
            pagedResult.TotalCount = await queryable.CountAsync();
            pagedResult.Items = await queryable.Skip((page - 1) * count).Take(count).ToListAsync();

            pagedResult.Count = pagedResult.Items.Count();
            Log.Logger.Information("Easiest games to complete count: {Count}", pagedResult.Count);
            return pagedResult;
        }

        public async Task<PagedResult<CompletedGameComposite>> GetPagedUserCompletedGamesAsync(string userId, int take, int skip)
        {
            Log.Logger.Information("Getting paged completed games for user {UserId}, {Take}, {Skip}", userId, take, skip);
            var pagedResult = new PagedResult<CompletedGameComposite>();
            var queryable = GetUserUserGamesQueryable(userId, true).AsNoTracking()
                .Where(ug => ug.UserAchievements.Count == ug.Game.Achievements.Count)
            .OrderByDescending(ug => ug.UserAchievements.Max(ua => ua.UnlockTime));

            pagedResult.Page = skip > 0 ? skip / take + 1 : 1;
            pagedResult.TotalCount = await queryable.CountAsync();
            pagedResult.Items = await queryable.Skip(skip).Take(take).Select(ug => new CompletedGameComposite(ug)).ToListAsync();
            Log.Logger.Information("Completed games count: {Count}", pagedResult.TotalCount);
            return pagedResult;
        }

        public async Task<AchievementsPage> GetUserAchievementsPageAsync(string userId, AchievementsQuery query)
        {
            Log.Logger.Information("Getting achievements page for user {UserId}, {AppId}, LockedOnly {LockedOnly}, Sort {Sort}, {Page}/{Count}",
                userId, query.AppId ?? "all", query.LockedOnly, query.Sort, query.Page, query.Count);

            var page = Math.Max(1, query.Page);
            var count = Math.Clamp(query.Count, 1, 200);
            var composites = GetUserAchievementCompositesQueryable(userId);

            // Counts below stay based on composites; exclusion only narrows the listed items.
            var itemsQuery = query.ExcludeCompletedGames
                ? GetUserAchievementCompositesQueryable(userId, incompleteGamesOnly: true)
                : composites;

            if (!string.IsNullOrWhiteSpace(query.AppId))
            {
                composites = composites.Where(a => a.AppID == query.AppId);
                itemsQuery = itemsQuery.Where(a => a.AppID == query.AppId);
            }

            var afterStatus = query.LockedOnly ? itemsQuery.Where(a => !a.Unlocked) : itemsQuery.Where(a => a.Unlocked);

            var filtered = afterStatus;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var pattern = $"%{query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
                filtered = filtered.Where(a =>
                    EF.Functions.Like(a.Name, pattern, "\\")
                    || EF.Functions.Like(a.Description, pattern, "\\")
                    || EF.Functions.Like(a.GameName, pattern, "\\"));
            }

            var sorted = query.Sort switch
            {
                AchievementSort.GlobalRateAsc => filtered.OrderBy(a => a.Percent == -1 ? 1 : 0).ThenBy(a => a.Percent),
                AchievementSort.NewestFirst => filtered.OrderByDescending(a => a.UnlockTime),
                AchievementSort.OldestFirst => filtered.OrderBy(a => a.UnlockTime),
                AchievementSort.NameAsc => filtered.OrderBy(a => a.Name),
                _ => filtered.OrderByDescending(a => a.Percent == -1 ? 0 : 1).ThenByDescending(a => a.Percent),
            };
            sorted = sorted.ThenBy(a => a.GameName).ThenBy(a => a.Name).ThenBy(a => a.Apiname);

            var totalCount = await filtered.CountAsync();
            var items = await sorted.Skip((page - 1) * count).Take(count).ToListAsync();
            var scoped = composites;
            var earnedCount = await scoped.CountAsync(a => a.Unlocked);
            var totalAchievements = await scoped.CountAsync();

            return new AchievementsPage
            {
                Items = items,
                Page = page,
                Count = count,
                TotalCount = totalCount,
                EarnedCount = earnedCount,
                TotalAchievements = totalAchievements,
            };
        }

        public async Task<GameDetails?> GetUserGameDetailsAsync(string userId, string appId)
        {
            var game = await GetUserUserGamesQueryable(userId).AsNoTracking()
                .Where(ug => ug.AppID == appId)
                .Select(ug => new
                {
                    ug.AppID,
                    ug.Game.Name,
                    ug.Game.Logo,
                    ug.HoursOnRecord,
                    ug.LastPlayedAt,
                    Earned = string.IsNullOrEmpty(ug.StatsLink) ? 0 : ug.UserAchievements.Count(ua => ua.UserId == userId),
                    Total = string.IsNullOrEmpty(ug.StatsLink) ? 0 : ug.Game.Achievements.Count
                })
                .SingleOrDefaultAsync();

            if (game == null) return null;

            return new GameDetails(game.AppID, game.Name, game.Logo,
                PlaytimeHours.TryParse(game.HoursOnRecord, out var hours) && double.IsFinite(hours) ? hours : null,
                game.LastPlayedAt, game.Earned, game.Total);
        }

        public IEnumerable<AchievementGameOption> GetUserAchievementGames(string userId)
        {
            Log.Logger.Information("Getting achievement games for picker, user {UserId}", userId);

            return GetUserUserGamesQueryable(userId, true)
                .Select(ug => new AchievementGameOption
                {
                    AppID = ug.Game.AppID,
                    Name = ug.Game.Name,
                    GameIcon = ug.Game.GameIcon,
                    Logo = ug.Game.Logo,
                    GameLogoSmall = ug.Game.GameLogoSmall,
                    TotalCount = ug.Game.Achievements.Count,
                    EarnedCount = ug.UserAchievements.Count(ua => ua.UserId == userId),
                    IsCompleted = ug.Game.Achievements.Count > 0 && ug.UserAchievements.Count(ua => ua.UserId == userId) == ug.Game.Achievements.Count,
                })
                .OrderBy(g => g.Name)
                .AsEnumerable();
        }
    }
}
