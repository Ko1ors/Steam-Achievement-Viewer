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

        public LibraryRefreshService(IServiceScopeFactory scopeFactory, ILogger<LibraryRefreshService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        /// <summary>
        /// Starts a background library refresh when the user has not been refreshed within
        /// <see cref="RefreshInterval"/>. Cheap enough to call on every profile request.
        /// </summary>
        public void RequestRefreshIfStale(string? steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return;

            var id = steamId.Trim();

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                if (!repository.TryClaimAutoUpdate(id, DateTime.UtcNow, DateTime.UtcNow - RefreshInterval))
                    return;
            }
            catch (Exception e)
            {
                // A failed staleness check must never break the profile request it was attached to.
                _logger.LogError(e, "Failed to check whether the library needs a refresh for {SteamId}", id);
                return;
            }

            _ = Task.Run(() => RefreshAsync(id));
        }

        private async Task RefreshAsync(string steamId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var steamService = scope.ServiceProvider.GetRequiredService<ISteamService>();

                _logger.LogInformation("Refreshing stale web library for {SteamId}", steamId);

                var profileResult = await steamService.TryUpdateProfileAsync(steamId);
                if (profileResult != ProfileUpdateResult.Success)
                {
                    _logger.LogWarning("Web library refresh skipped for {SteamId}, profile result {Result}", steamId, profileResult);
                    ReleaseClaim(steamId, retryImmediately: profileResult == ProfileUpdateResult.Failed);
                    return;
                }

                var gamesResult = await steamService.TryUpdateGamesAsync(steamId);
                if (gamesResult != GamesUpdateResult.Success)
                {
                    _logger.LogWarning("Web library refresh skipped for {SteamId}, game list result {Result}", steamId, gamesResult);
                    // A missing API key is a configuration problem, not a transient one: keep the
                    // claim so visits do not keep asking Steam while the key stays unset.
                    ReleaseClaim(steamId, retryImmediately: gamesResult == GamesUpdateResult.Failed);
                    return;
                }

                var repository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                var queue = scope.ServiceProvider.GetRequiredService<IQueueService<UserGameEntity>>();
                var toQueue = repository.GetPlayedSinceSyncToQueue(steamId, AchievementsResyncInterval).ToList();
                if (toQueue.Count > 0)
                {
                    _logger.LogInformation("Queueing {Count} games played since sync for {SteamId}", toQueue.Count, steamId);
                    queue.Add(toQueue);
                }

                _logger.LogInformation("Web library refresh finished for {SteamId}", steamId);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Web library refresh failed for {SteamId}", steamId);
                ReleaseClaim(steamId, retryImmediately: true);
            }
        }

        private void ReleaseClaim(string steamId, bool retryImmediately)
        {
            // A permanent failure (private or missing profile) keeps the claim so visits do not
            // hammer Steam; a transient failure becomes eligible again after the retry delay.
            if (!retryImmediately)
                return;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                repository.SetLastAutoUpdateUtc(steamId, DateTime.UtcNow - RefreshInterval + FailedRefreshRetryDelay);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to release the web library refresh claim for {SteamId}", steamId);
            }
        }
    }
}
