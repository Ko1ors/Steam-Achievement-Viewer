using AutoMapper;
using Sav.Common.Interfaces;
using Sav.Common.Logs;
using Sav.Common.Mapping;
using Sav.Common.Models.SteamApi;
using Sav.Infrastructure.Entities;
using System.Xml;
using System.Xml.Serialization;

namespace Sav.Common.Services
{
    public class AchievementsWorkerService : IAchievementsWorkerService
    {
        private const string XmlProfileError = "The specified profile could not be found.";

        private readonly IQueueService<UserGameEntity> _queueService;
        private readonly ISteamService _steamService;
        private readonly IAchievementsSyncTrackerService _syncTracker;
        private readonly IUserEntityRepository _userRepository;
        private readonly IEntityRepository<GameEntity> _gameRepository;
        private readonly IEntityRepository<AchievementEntity> _achievementRepository;
        private readonly IEntityRepository<UserAchievementEntity> _userAchievementRepository;
        private readonly IMapper _mapper;
        private readonly IClientService<XmlDocument> _xmlClient;
        private readonly Random _random;

        public bool IsStarted { get; set; }

        public bool IsRunning { get; set; }

        public AchievementsWorkerService(IQueueService<UserGameEntity> queueService, ISteamService steamService, IAchievementsSyncTrackerService syncTracker,
            IUserEntityRepository userRepository, IGameEntityRepository gameRepository, IEntityRepository<AchievementEntity> achievementRepository,
            IEntityRepository<UserAchievementEntity> userAchievementRepository, IMapper mapper, IClientService<XmlDocument> xmlClient)
        {
            _queueService = queueService;
            _steamService = steamService;
            _syncTracker = syncTracker;
            _userRepository = userRepository;
            _gameRepository = gameRepository;
            _achievementRepository = achievementRepository;
            _userAchievementRepository = userAchievementRepository;
            _mapper = mapper;
            _xmlClient = xmlClient;
            _random = new Random();
        }

        public async Task StartAsync(CancellationToken token)
        {
            Log.Logger.Information("AchievementsWorkerService starting");
            if (IsRunning)
            {
                Log.Logger.Information("AchievementsWorkerService already running");
                return;
            }

            IsStarted = true;
            IsRunning = true;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    await ExecuteWorkAsync();

                    try
                    {
                        await Task.Delay(1000, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                IsRunning = false;
                IsStarted = false;
                Log.Logger.Warning("AchievementsWorkerService stopping");
            }
        }

        private int GetRandomParameter() => _random.Next(0, 100000);

        private async Task ExecuteWorkAsync()
        {
            if (_queueService.Size == 0)
                return;

            var userGame = _queueService.Get();
            if (userGame is null)
                return;

            var gameName = userGame.AppID;
            var requeued = false;
            string? syncError = null;

            _syncTracker.OnGameProcessingStarted(userGame.UserId);
            SaveSyncStatus(userGame, GameSyncStatus.Syncing, null);
            try
            {
                Log.Logger.Information("Processing user game {UserId}, {AppID}", userGame.UserId, userGame.AppID);

                var gameEntity = _gameRepository.GetByKeys(userGame.AppID);
                if (gameEntity is not null)
                    gameName = gameEntity.Name;

                var response = await _xmlClient.SendGetRequest($"{userGame.StatsLink}/?xml={GetRandomParameter()}");
                if (response.InnerText == XmlProfileError || response.InnerText == "")
                {
                    Log.Logger.Warning("Failed to get achievements for {UserId}, {AppID}", userGame.UserId, userGame.AppID);
                    syncError = "Steam did not return achievement data for this game.";
                    return;
                }

                Achievements achievementsResponse = null;
                List<AchievementEntity> achievements = null;
                IEnumerable<UserAchievementEntity> userAchievements = null;
                using (XmlReader reader = new XmlNodeReader(response))
                {
                    var serializer = new XmlSerializer(typeof(Game));
                    reader.ReadToDescendant("game");
                    var game_ = (Game)serializer.Deserialize(reader);
                    serializer = new XmlSerializer(typeof(Achievements));
                    reader.ReadToNextSibling("achievements");
                    achievementsResponse = (Achievements)serializer.Deserialize(reader);
                    if (achievementsResponse is null)
                    {
                        Log.Logger.Warning("Failed to deserialize achievements for {UserId}, {AppID}", userGame.UserId, userGame.AppID);
                        syncError = "Achievements could not be read from the Steam response.";
                        return;
                    }

                    userAchievements = achievementsResponse.Achievement.Where(a => a.Closed == "1").Select(a => new UserAchievementEntity()
                    {
                        UserId = userGame.UserId,
                        AppID = userGame.AppID,
                        Apiname = a.Apiname,
                        UnlockTime = a.UnlockTime
                    });
                    achievements = _mapper.MapMultiple<List<AchievementEntity>>(achievementsResponse.Achievement, gameEntity);

                    gameEntity.GameLogoSmall = game_.GameLogoSmall;
                    gameEntity.GameIcon = game_.GameIcon;
                    await _gameRepository.UpdateAsync(gameEntity);
                    Log.Logger.Information("Game {AppID} updated, achievements count: {Count}", userGame.AppID, achievements.Count);
                }
                if (achievements == null)
                {
                    syncError = "Achievements could not be read from the Steam response.";
                    return;
                }

                var rates = await _xmlClient.SendGetRequest($"https://api.steampowered.com/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v0002/?gameid={userGame.AppID}&format=xml");
                ApplyGlobalRates(rates, achievements, _achievementRepository.Get(a => a.AppID == userGame.AppID));

                await _achievementRepository.AddOrUpdateRangeAsync(achievements);
                await _userAchievementRepository.AddOrUpdateRangeAsync(userAchievements);
                _steamService.AchievementsDataChanged();
                Log.Logger.Information("User game {UserId}, {AppID} processed", userGame.UserId, userGame.AppID);
            }
            catch (Exception e)
            {
                Log.Logger.Error(e, "Failed to process user game {UserId}, {AppID}", userGame.UserId, userGame.AppID);
                _queueService.Add(userGame);
                requeued = true;
                syncError = e.Message;
            }
            finally
            {
                if (requeued)
                    _syncTracker.OnGameProcessingFailed(userGame.UserId);
                else
                    _syncTracker.OnGameProcessed(userGame.UserId, gameName);

                SaveSyncStatus(userGame,
                    syncError is null ? GameSyncStatus.Synced : GameSyncStatus.Failed,
                    syncError is null ? null : Shorten(syncError));

                ReportProgress(userGame.UserId);
            }
        }

        private void SaveSyncStatus(UserGameEntity userGame, GameSyncStatus status, string? error)
        {
            try
            {
                _userRepository.SetGameSyncStatus(userGame.UserId, userGame.AppID, status, error);
            }
            catch (Exception e)
            {
                Log.Logger.Error(e, "Failed to save the sync status of user game {UserId}, {AppID}", userGame.UserId, userGame.AppID);
            }
        }

        private static string Shorten(string message) => message.Length <= 500 ? message : message[..500];

        private void ReportProgress(string? steamId)
        {
            var progress = _syncTracker.GetProgress(steamId);
            _steamService.ReportAchievementsProgress(progress.TotalGames, progress.ProcessedGames, progress.LastGameName ?? string.Empty);
        }

        public static void ApplyGlobalRates(XmlDocument response, IEnumerable<AchievementEntity> achievements,
            IEnumerable<AchievementEntity> saved)
        {
            var rates = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlNode entry in response.GetElementsByTagName("achievements").OfType<XmlElement>()
                .SelectMany(group => group.ChildNodes.OfType<XmlElement>()))
            {
                var name = entry["name"]?.InnerText;
                if (entry.Name == "achievement" && !string.IsNullOrWhiteSpace(name)
                    && float.TryParse(entry["percent"]?.InnerText, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var percent)
                    && percent is >= 0 and <= 100)
                    rates.TryAdd(name, percent);
            }

            Dictionary<string, float>? cached = null;
            foreach (var achievement in achievements)
            {
                if (!rates.TryGetValue(achievement.Apiname, out var percent))
                {
                    cached ??= saved.ToDictionary(a => a.Apiname, a => a.Percent);
                    percent = cached.GetValueOrDefault(achievement.Apiname, -1);
                }
                achievement.Percent = percent;
            }
        }
    }
}
