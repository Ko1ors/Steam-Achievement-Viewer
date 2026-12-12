using Sav.Common;
using Sav.Common.Interfaces;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;

namespace Sav.WebApp.Services
{
    /// <summary>
    /// Desktop refreshes the single configured user. Web refreshes every known user on the global
    /// interval, tracking the last run on each user row.
    /// </summary>
    public class AutoUpdateBackgroundService : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AutoUpdateBackgroundService> _logger;

        public AutoUpdateBackgroundService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<AutoUpdateBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(CheckInterval);

            do
            {
                await TryRunUpdateAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task TryRunUpdateAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
                var settings = settingsService.Get();
                var interval = TimeSpan.FromMinutes(Math.Max(1, settings.AutoUpdateIntervalMinutes));

                if (GetAppMode() == AppMode.Web)
                {
                    var userRepository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                    foreach (var user in userRepository.GetUsersForAutoUpdate())
                    {
                        if (user.LastAutoUpdateUtc is { } lastUpdate && DateTime.UtcNow - lastUpdate < interval)
                            continue;

                        await RunUpdateForUserAsync(scope.ServiceProvider, user.SteamID64, userRepository, stoppingToken);
                    }

                    return;
                }

                if (string.IsNullOrWhiteSpace(settings.SteamID))
                    return;

                if (settings.LastAutoUpdateUtc is { } desktopLastUpdate && DateTime.UtcNow - desktopLastUpdate < interval)
                    return;

                await RunUpdateForUserAsync(scope.ServiceProvider, settings.SteamID, null, stoppingToken);
                settings.LastAutoUpdateUtc = DateTime.UtcNow;
                settingsService.Save(settings);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown.
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Auto update failed");
            }
        }

        private async Task RunUpdateForUserAsync(IServiceProvider services, string steamId, IUserEntityRepository? userRepository, CancellationToken stoppingToken)
        {
            var steamService = services.GetRequiredService<ISteamService>();
            _logger.LogInformation("Auto update started for {SteamId}", steamId);

            var profileResult = await steamService.TryUpdateProfileAsync(steamId);
            if (profileResult == ProfileUpdateResult.Success)
            {
                var gamesResult = await steamService.TryUpdateGamesAsync(steamId);
                _logger.LogInformation("Auto update game list result for {SteamId}: {Result}", steamId, gamesResult);
            }

            steamService.QueueAchievementsUpdate(steamId);

            userRepository?.SetLastAutoUpdateUtc(steamId, DateTime.UtcNow);
            _logger.LogInformation("Auto update finished for {SteamId}, profile {ProfileResult}", steamId, profileResult);
            stoppingToken.ThrowIfCancellationRequested();
        }

        private AppMode GetAppMode()
        {
            return _configuration.GetValue<AppMode>("AppMode", AppMode.Desktop);
        }
    }
}
