using System.Collections.Concurrent;
using Sav.Common.Interfaces;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;

namespace Sav.WebApp.Services
{
    /// <summary>
    /// Refreshes a web visitor's Steam library when their stored data is older than the fixed
    /// server interval. Web settings are server-managed, so the interval is not user-configurable.
    /// </summary>
    public class LibraryRefreshService
    {
        /// <summary>
        /// A visit refreshes the profile and game list when the last refresh is older than this.
        /// </summary>
        public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(1);

        /// <summary>A transient failure is retried on a visit after this delay instead of the full interval.</summary>
        public static readonly TimeSpan FailedRefreshRetryDelay = TimeSpan.FromMinutes(10);

        /// <summary>Matches the Steam service resync interval: a game is re-synced at most this often.</summary>
        private static readonly TimeSpan AchievementsResyncInterval = TimeSpan.FromDays(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<LibraryRefreshService> _logger;
        private readonly RefreshThrottle _throttle;

        private readonly ConcurrentDictionary<string, RefreshReport> _reports = new(StringComparer.Ordinal);

        public LibraryRefreshService(IServiceScopeFactory scopeFactory, ILogger<LibraryRefreshService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _throttle = new RefreshThrottle(RefreshInterval, FailedRefreshRetryDelay);
        }

        /// <summary>
        /// What the most recent refresh of one visitor did. Hosting offers no log access from the
        /// site itself, so the outcome of the last attempt is kept in memory for diagnosis.
        /// </summary>
        public RefreshReport? GetLastReport(string? steamId) =>
            string.IsNullOrWhiteSpace(steamId) ? null : _reports.GetValueOrDefault(steamId.Trim());

        /// <summary>
        /// Records that the library was just refreshed, so the next visit does not start another
        /// automatic refresh.
        /// </summary>
        public void MarkRefreshed(string? steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return;

            _throttle.MarkRefreshed(steamId.Trim(), DateTime.UtcNow);
        }

        /// <summary>
        /// Starts a background library refresh when the user has not been refreshed within
        /// <see cref="RefreshInterval"/>. Returns true when a refresh was started.
        /// </summary>
        public bool RequestRefreshIfStale(string? steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return false;

            var id = steamId.Trim();
            if (!_throttle.TryClaim(id, DateTime.UtcNow))
                return false;

            _ = Task.Run(() => RefreshAsync(id));
            return true;
        }

        private async Task RefreshAsync(string steamId)
        {
            var report = new RefreshReport { SteamId = steamId, StartedAt = DateTime.UtcNow };

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var steamService = scope.ServiceProvider.GetRequiredService<ISteamService>();

                _logger.LogInformation("Refreshing stale web library for {SteamId}", steamId);

                var profileResult = await steamService.TryUpdateProfileAsync(steamId);
                report.ProfileResult = profileResult.ToString();
                if (profileResult != ProfileUpdateResult.Success)
                {
                    // A stale profile must not stop the refresh: the game list and the played-since
                    // queue do not depend on it, and losing them is what keeps recent games hidden.
                    _logger.LogWarning("Profile refresh for {SteamId} returned {Result}, continuing with the game list", steamId, profileResult);
                    if (profileResult == ProfileUpdateResult.Failed)
                        _throttle.ReleaseAfterFailure(steamId, DateTime.UtcNow);
                }

                var gamesResult = await steamService.TryUpdateGamesAsync(steamId);
                report.GamesResult = gamesResult.ToString();
                report.GamesSource = steamService.LastGamesSource;
                report.GamesCount = steamService.LastGamesCount;
                report.GamesError = steamService.LastGamesError;
                report.GamesWithPlayDates = steamService.LastGamesWithPlayDates;
                report.GamesPlayedSinceRefresh = steamService.LastGamesPlayedSinceRefresh;
                report.GamesMaxPlayedAt = steamService.LastGamesMaxPlayedAt;
                report.GamesSample = scope.ServiceProvider.GetRequiredService<ISteamApiClientService>().LastOwnedGamesSample;
                if (gamesResult != GamesUpdateResult.Success)
                {
                    _logger.LogWarning("Web library refresh skipped for {SteamId}, game list result {Result}", steamId, gamesResult);
                    // A missing API key is a configuration problem, not a transient one.
                    if (gamesResult == GamesUpdateResult.Failed)
                        _throttle.ReleaseAfterFailure(steamId, DateTime.UtcNow);
                    return;
                }

                var repository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                var queue = scope.ServiceProvider.GetRequiredService<IQueueService<UserGameEntity>>();
                report.MaxLastPlayedAt = repository.GetMaxLastPlayedAt(steamId);
                var toQueue = repository.GetPlayedSinceSyncToQueue(steamId, AchievementsResyncInterval).ToList();
                report.QueuedCount = toQueue.Count;
                if (toQueue.Count > 0)
                {
                    _logger.LogInformation("Queueing {Count} games played since sync for {SteamId}", toQueue.Count, steamId);
                    queue.Add(toQueue);
                }

                _logger.LogInformation("Web library refresh finished for {SteamId}", steamId);
            }
            catch (Exception e)
            {
                report.Error = $"{e.GetType().Name}: {e.Message}";
                _logger.LogError(e, "Web library refresh failed for {SteamId}", steamId);
                _throttle.ReleaseAfterFailure(steamId, DateTime.UtcNow);
            }
            finally
            {
                report.FinishedAt = DateTime.UtcNow;
                _reports[steamId] = report;
            }
        }

        public sealed class RefreshReport
        {
            public string? SteamId { get; set; }

            public DateTime StartedAt { get; set; }

            public DateTime? FinishedAt { get; set; }

            public string? ProfileResult { get; set; }

            public string? GamesResult { get; set; }

            /// <summary>"webapi" or "xml": where the game list came from.</summary>
            public string? GamesSource { get; set; }

            public int GamesCount { get; set; }

            /// <summary>Game-list failure detail when the source could not deliver.</summary>
            public string? GamesError { get; set; }

            /// <summary>Games that carried a play date in the refreshed list.</summary>
            public int GamesWithPlayDates { get; set; }

            /// <summary>Games whose recorded playtime grew during the refresh.</summary>
            public int GamesPlayedSinceRefresh { get; set; }

            /// <summary>Newest play date Steam returned in the refreshed list.</summary>
            public DateTime? GamesMaxPlayedAt { get; set; }

            /// <summary>First 300 characters of the raw owned-games response, for diagnosis.</summary>
            public string? GamesSample { get; set; }

            public int QueuedCount { get; set; }

            /// <summary>Newest play date in the database after the game-list refresh.</summary>
            public DateTime? MaxLastPlayedAt { get; set; }

            public string? Error { get; set; }
        }
    }
}
