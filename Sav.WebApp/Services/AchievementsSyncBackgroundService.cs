using Sav.Common.Interfaces;
using Sav.Infrastructure.Entities;

namespace Sav.WebApp.Services
{
    public class AchievementsSyncBackgroundService : BackgroundService
    {
        private const int DefaultWorkerCount = 5;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AchievementsSyncBackgroundService> _logger;

        public AchievementsSyncBackgroundService(IServiceScopeFactory scopeFactory, IConfiguration configuration,
            ILogger<AchievementsSyncBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            MarkInterruptedSyncsAsFailed();
            RequeueGamesAwaitingSync();

            var workerCount = Math.Max(1, _configuration.GetValue("AchievementsSync:WorkerCount", DefaultWorkerCount));
            _logger.LogInformation("Starting {WorkerCount} achievements sync workers", workerCount);

            var workers = Enumerable.Range(0, workerCount).Select(index => RunWorkerAsync(index, stoppingToken));
            await Task.WhenAll(workers);

            _logger.LogInformation("Achievements sync workers stopped");
        }

        private void MarkInterruptedSyncsAsFailed()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                scope.ServiceProvider.GetRequiredService<IUserEntityRepository>().ResetInterruptedSyncs();
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to reset interrupted achievements syncs");
            }
        }

        private void RequeueGamesAwaitingSync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IUserEntityRepository>();
                var queue = scope.ServiceProvider.GetRequiredService<IQueueService<UserGameEntity>>();

                foreach (var steamId in repository.GetKnownSteamIds())
                {
                    var awaitingSync = repository.GetGamesAwaitingSync(steamId);
                    if (awaitingSync.Count > 0)
                        _logger.LogInformation("Requeueing {Count} games awaiting sync for user {SteamId}", awaitingSync.Count, steamId);
                    queue.Add(awaitingSync);
                }
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to requeue games awaiting sync after startup");
            }
        }

        private async Task RunWorkerAsync(int index, CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var worker = scope.ServiceProvider.GetRequiredService<IAchievementsWorkerService>();
                await worker.StartAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown.
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Achievements sync worker {Index} crashed", index);
            }
        }
    }
}
