using AutoMapper;
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using Sav.Common.Interfaces;
using Sav.Common.Logs;
using Sav.Common.Mapping;
using Sav.Common.Models;
using Sav.Common.Models.SteamApi;
using Sav.Infrastructure.Entities;
using Serilog.Core;
using SteamAchievementViewer.Models;
using SteamAchievementViewer.Models.SteamApi;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using Profile = SteamAchievementViewer.Models.SteamApi.Profile;

namespace Sav.Common.Services
{
    public class SteamService : ISteamService
    {
        private const string XmlProfileError = "The specified profile could not be found.";
        private static readonly TimeSpan AchievementsResyncInterval = TimeSpan.FromDays(1);
        private static readonly TimeSpan FailedSyncRetryInterval = TimeSpan.FromHours(1);

        private readonly Random _random;
        private readonly IClientService<XmlDocument> _xmlClient;
        private readonly ISteamApiClientService _steamApiClientService;
        private readonly IQueueService<UserGameEntity> _gameQueueService;
        private readonly IMapper _mapper;

        private readonly IUserEntityRepository _userRepository;
        private readonly IEntityRepository<GameEntity> _gameRepository;
        private readonly IEntityRepository<UserGameEntity> _userGameRepository;
        private readonly ICurrentUserService _currentUserService;
        private readonly ISettingsService _settingsService;

        public event AchievementProgressUpdatedDelegate OnAchievementProgressUpdated;

        public string? LastGamesSource { get; private set; }

        public int LastGamesCount { get; private set; }

        public string? LastGamesError { get; private set; }

        public int LastGamesWithPlayDates { get; private set; }

        /// <summary>Games whose recorded playtime grew during the last game-list refresh.</summary>
        public int LastGamesPlayedSinceRefresh { get; private set; }

        public DateTime? LastGamesMaxPlayedAt { get; private set; }

        private bool _refreshRequired;
        private HttpClient _httpClient;

        private HttpClient httpClient
        {
            get
            {
                _httpClient ??= new HttpClient();
                return _httpClient;
            }
        }

        public SteamService(IClientService<XmlDocument> xmlClient, ISteamApiClientService steamApiClientService, IQueueService<UserGameEntity> gameQueueService, IMapper mapper,
            IUserEntityRepository userRepository, IGameEntityRepository gameRepository,
            IEntityRepository<UserGameEntity> userGameRepository, ICurrentUserService currentUserService,
            ISettingsService settingsService)
        {
            _xmlClient = xmlClient;
            _steamApiClientService = steamApiClientService;
            _gameQueueService = gameQueueService;
            _mapper = mapper;
            _userRepository = userRepository;
            _gameRepository = gameRepository;
            _userGameRepository = userGameRepository;
            _currentUserService = currentUserService;
            _settingsService = settingsService;

            _random = new Random();
            _refreshRequired = false;
        }

        //private bool Start()
        //{
        //    Log.Logger.Information("SteamService started");

        //    if (Settings.Default.SteamID == "-1")
        //    {
        //        Log.Logger.Information("SteamID is not set");
        //        return false;
        //    }

        //    LoadProfile(Settings.Default.SteamID);

        //    Log.Logger.Information("SteamService started successfully");
        //    return true;
        //}

        private int GetRandomParameter() => _random.Next(0, 100000);

        public async Task<bool> UpdateGamesAsync(string steamID)
        {
            return await TryUpdateGamesAsync(steamID) == GamesUpdateResult.Success;
        }

        public async Task<GamesUpdateResult> TryUpdateGamesAsync(string steamID)
        {
            try
            {
                List<GameEntity> games;
                List<UserGameEntity> userGames;

                var currentUser = _userRepository.GetByKeys(steamID);

                // The public games XML feed no longer serves play dates (and now redirects), so the
                // Web API is the primary source: it carries last-played, which the refresh queue and
                // the recently-played reports depend on. The XML stays only as a no-key fallback.
                var steamApiKey = _settingsService.Get().SteamApiKey;
                var ownedGames = string.IsNullOrWhiteSpace(steamApiKey)
                    ? Enumerable.Empty<Game>()
                    : await _steamApiClientService.GetOwnedGamesAsync(steamID, steamApiKey);

                if (ownedGames.Any())
                {
                    LastGamesSource = "webapi";
                    games = _mapper.Map<List<GameEntity>>(ownedGames);
                    userGames = _mapper.MapMultiple<List<UserGameEntity>>(ownedGames, currentUser);
                }
                else
                {
                    var response = await _xmlClient.SendGetRequest($"https://steamcommunity.com/profiles/{steamID}/games?tab=all&xml={GetRandomParameter()}");

                    if (response.InnerText == XmlProfileError || string.IsNullOrEmpty(response.InnerText))
                    {
                        LastGamesSource = null;
                        LastGamesError = string.IsNullOrWhiteSpace(steamApiKey)
                            ? "No Steam Web API key is configured and the community game feed returned nothing."
                            : "The Steam Web API returned no games and the community game feed returned nothing.";
                        Log.Logger.Warning("The game list could not be retrieved for {SteamId}", steamID);
                        return string.IsNullOrWhiteSpace(steamApiKey) ? GamesUpdateResult.MissingApiKey : GamesUpdateResult.Failed;
                    }

                    LastGamesSource = "xml";
                    var serializer = new XmlSerializer(typeof(GamesList));
                    using (XmlReader reader = new XmlNodeReader(response))
                    {
                        var gamesList = (GamesList)serializer.Deserialize(reader);
                        games = _mapper.Map<List<GameEntity>>(gamesList.Games.Game);
                        userGames = _mapper.MapMultiple<List<UserGameEntity>>(gamesList.Games.Game, currentUser);
                    }
                }

                // TODO: check and implement parallel add or update
                //await Parallel.ForEachAsync(games, new ParallelOptions() { MaxDegreeOfParallelism = Environment.ProcessorCount * 10 }, async (game, token) =>
                //{
                //    await new EntityRepository<GameEntity>().AddOrUpdateAsync(game);
                //});
                //await Parallel.ForEachAsync(userGames, new ParallelOptions() { MaxDegreeOfParallelism = Environment.ProcessorCount * 10 }, async (userGame, token) =>
                //{
                //    await new EntityRepository<UserGameEntity>().AddOrUpdateAsync(userGame);
                //});

                await _gameRepository.AddOrUpdateRangeAsync(games);
                await AddOrUpdateUserGamesAsync(steamID, userGames);

                if (games.Count == 0)
                {
                    LastGamesError = "No games were returned for this profile.";
                    Log.Logger.Warning("No games were returned for {SteamId}", steamID);
                    return GamesUpdateResult.Failed;
                }

                LastGamesCount = games.Count;
                LastGamesError = null;
                var freshlyPlayed = userGames.Where(ug => ug.LastPlayedAt != null).ToList();
                LastGamesWithPlayDates = freshlyPlayed.Count;
                LastGamesMaxPlayedAt = freshlyPlayed.Count == 0
                    ? null
                    : freshlyPlayed.Max(ug => ug.LastPlayedAt);
                return GamesUpdateResult.Success;
            }
            catch (Exception e)
            {
                LastGamesSource = null;
                LastGamesError = $"{e.GetType().Name}: {e.Message}";
                Log.Logger.Error(e, "Failed to update the game list for {SteamId}", steamID);
                return GamesUpdateResult.Failed;
            }
        }

        private async Task AddOrUpdateUserGamesAsync(string steamId, IReadOnlyList<UserGameEntity> refreshedGames)
        {
            var existingGames = _userGameRepository.Get(ug => ug.UserId == steamId).ToDictionary(ug => ug.AppID);
            var newGames = new List<UserGameEntity>();
            var playedSinceRefresh = 0;

            foreach (var refreshed in refreshedGames)
            {
                if (!existingGames.TryGetValue(refreshed.AppID, out var existing))
                {
                    newGames.Add(refreshed);
                    continue;
                }

                var previousHours = existing.HoursOnRecord;
                existing.StatsLink = refreshed.StatsLink;
                existing.HoursOnRecord = refreshed.HoursOnRecord;
                existing.HoursLast2Weeks = refreshed.HoursLast2Weeks;
                existing.LastPlayedAt = refreshed.LastPlayedAt ?? existing.LastPlayedAt;

                // Steam no longer returns a last-played timestamp for every owned game. Growing
                // playtime, or any playtime in the last two weeks, is the reliable sign that the game
                // was played; without it a played game would never be re-synced.
                if (PlayedSinceLastRefresh(previousHours, refreshed.HoursOnRecord)
                    || PlayedInLastTwoWeeks(refreshed.HoursLast2Weeks))
                {
                    existing.LastPlayedAt = DateTime.Now;
                    playedSinceRefresh++;
                }

                existing.Updated = DateTime.Now;
            }

            await _userGameRepository.AddOrUpdateRangeAsync(newGames);
            await _userGameRepository.SaveChangesAsync();

            LastGamesPlayedSinceRefresh = playedSinceRefresh;
        }

        /// <summary>
        /// Whether recorded playtime grew between two refreshes. Steam's owned-games response can omit
        /// the last-played timestamp entirely, and without this a played game would never be re-synced.
        /// </summary>
        public static bool PlayedSinceLastRefresh(string? previousHours, string? currentHours)
        {
            if (string.IsNullOrWhiteSpace(currentHours))
                return false;

            if (!double.TryParse(currentHours, NumberStyles.Float, CultureInfo.InvariantCulture, out var current))
                return false;

            if (string.IsNullOrWhiteSpace(previousHours)
                || !double.TryParse(previousHours, NumberStyles.Float, CultureInfo.InvariantCulture, out var previous))
                return current > 0;

            return current > previous;
        }

        /// <summary>
        /// Whether the game recorded any playtime in the last two weeks. Steam reports this even when
        /// it withholds the exact last-played timestamp.
        /// </summary>
        public static bool PlayedInLastTwoWeeks(string? twoWeekHours)
        {
            if (string.IsNullOrWhiteSpace(twoWeekHours))
                return false;

            return double.TryParse(twoWeekHours, NumberStyles.Float, CultureInfo.InvariantCulture, out var hours)
                && hours > 0;
        }

        public async Task<bool> UpdateProfileAsync(string steamID)
        {
            return await TryUpdateProfileAsync(steamID) == ProfileUpdateResult.Success;
        }

        public async Task<ProfileUpdateResult> TryUpdateProfileAsync(string steamID)
        {
            try
            {
                var response = await _xmlClient.SendGetRequest($"https://steamcommunity.com/profiles/{steamID}/?xml={GetRandomParameter()}");
                if (response.InnerText == XmlProfileError)
                    return ProfileUpdateResult.NotFound;
                if (string.IsNullOrEmpty(response.InnerText))
                {
                    // Steam throttles or blocks the community XML for some hosts. The Web API serves
                    // the same public fields, so the profile refresh falls back instead of failing.
                    return await TryUpdateProfileFromApiAsync(steamID);
                }

                Profile profile;
                XmlSerializer serializer = new XmlSerializer(typeof(Profile));
                using (XmlReader reader = new XmlNodeReader(response))
                {
                    profile = (Profile)serializer.Deserialize(reader);
                }

                if (profile.PrivacyState != "public")
                    return ProfileUpdateResult.Private;

                var user = _mapper.Map<UserEntity>(profile);
                var avatarModel = await GetDataFromSteamProfileAsync(profile.SteamID64);
                if (!string.IsNullOrWhiteSpace(avatarModel?.AvatarUrl))
                {
                    user.AvatarFull = avatarModel.AvatarUrl;
                    user.AvatarFrame = avatarModel.FrameUrl;
                }
                _userRepository.AddOrUpdate(user);

                _currentUserService.SetCurrentUser(steamID);
                return ProfileUpdateResult.Success;
            }
            catch (Exception e)
            {
                Log.Logger.Error(e, "Failed to update the profile {SteamID}", steamID);
                return await TryUpdateProfileFromApiAsync(steamID);
            }
        }

        /// <summary>
        /// Fallback profile refresh through <c>ISteamUser/GetPlayerSummaries</c>. Only the fields the
        /// API exposes are replaced; everything the community XML provides (frame, summary, ban
        /// state) keeps its stored value.
        /// </summary>
        private async Task<ProfileUpdateResult> TryUpdateProfileFromApiAsync(string steamID)
        {
            try
            {
                var steamApiKey = _settingsService.Get().SteamApiKey;
                if (string.IsNullOrWhiteSpace(steamApiKey))
                {
                    Log.Logger.Warning("Steam Web API key is not set, the profile cannot be refreshed for {SteamId}", steamID);
                    return ProfileUpdateResult.Failed;
                }

                var summary = await _steamApiClientService.GetPlayerSummaryAsync(steamID, steamApiKey);
                if (summary is null)
                    return ProfileUpdateResult.Failed;

                if (summary.CommunityVisibilityState == 1)
                    return ProfileUpdateResult.Private;

                var user = _userRepository.GetByKeys(steamID) ?? new UserEntity
                {
                    SteamID64 = steamID,
                    StateMessage = string.Empty,
                    TradeBanState = string.Empty,
                    CustomURL = string.Empty,
                };

                if (!string.IsNullOrWhiteSpace(summary.PersonaName))
                    user.SteamID = summary.PersonaName;

                user.OnlineState = MapPersonaState(summary.PersonaState);
                user.PrivacyState = summary.CommunityVisibilityState == 3 ? "public" : "friendsonly";
                user.VisibilityState = summary.CommunityVisibilityState;

                if (!string.IsNullOrWhiteSpace(summary.Avatar))
                    user.AvatarIcon = summary.Avatar;
                if (!string.IsNullOrWhiteSpace(summary.AvatarMedium))
                    user.AvatarMedium = summary.AvatarMedium;
                if (!string.IsNullOrWhiteSpace(summary.AvatarFull))
                    user.AvatarFull = summary.AvatarFull;
                if (summary.TimeCreated is { } created)
                    user.MemberSince = DateTimeOffset.FromUnixTimeSeconds(created).LocalDateTime;
                if (string.IsNullOrWhiteSpace(user.Location) && !string.IsNullOrWhiteSpace(summary.CountryCode))
                    user.Location = summary.CountryCode;

                _userRepository.AddOrUpdate(user);

                _currentUserService.SetCurrentUser(steamID);
                return ProfileUpdateResult.Success;
            }
            catch (Exception e)
            {
                Log.Logger.Error(e, "Failed to update the profile {SteamID} through the Steam Web API", steamID);
                return ProfileUpdateResult.Failed;
            }
        }

        private static string MapPersonaState(int personaState) => personaState switch
        {
            1 => "online",
            2 => "busy",
            3 => "away",
            4 => "snooze",
            5 => "trade",
            6 => "play",
            _ => "offline",
        };

        private async Task<AvatarModel> GetDataFromSteamProfileAsync(string steamID)
        {
            try
            {
                string profileUrl = $"https://steamcommunity.com/profiles/{steamID}";

                // Download the HTML content of the user's Steam profile page
                string htmlContent = await httpClient.GetStringAsync(profileUrl);

                // Load the HTML content into an HtmlDocument object
                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                // Find the <div> element that contains the user's avatar
                HtmlNode avatarDiv = doc.DocumentNode.SelectSingleNode("//div[@class='playerAvatarAutoSizeInner']");

                if (avatarDiv is null)
                    return default;

                return new AvatarModel
                {
                    AvatarUrl = GetImageUrl(avatarDiv.SelectSingleNode("picture/img")),
                    FrameUrl = GetImageUrl(avatarDiv.SelectSingleNode("div[@class='profile_avatar_frame']//img"))
                };
            }
            catch (Exception e)
            {
                return default;
            }
        }

        private static string GetImageUrl(HtmlNode image)
        {
            // Steam serves the avatar through srcset only, while the frame keeps a regular src attribute
            var url = image?.GetAttributeValue("srcset", "");
            if (string.IsNullOrWhiteSpace(url))
                url = image?.GetAttributeValue("src", "");

            return string.IsNullOrWhiteSpace(url) ? string.Empty : url.Split(' ')[0];
        }

        public bool IsLogged()
        {
            return _currentUserService.IsAuthenticated;
        }

        public void LoadProfile(string steamID)
        {
            Log.Logger.Information("Loading profile for SteamID: {SteamID}", steamID);
            _currentUserService.SetCurrentUser(steamID);
        }

        public void SaveSettingsInfo()
        {
            //Settings.Default.LastUpdate = DateTime.Now;
            //Settings.Default.SteamID = _steamID;
            //Settings.Default.Save();
            //Log.Logger.Information("Settings saved {SteamID}, {LastUpdate}", _steamID, Settings.Default.LastUpdate);
        }

        private void ValidateDBRefresh()
        {
            Log.Logger.Information("Validating DB refresh, {RefreshRequired}", _refreshRequired);
            if (_refreshRequired)
            {
                _refreshRequired = false;
                _userRepository.Refresh();
            }
        }

        public UserEntity GetUser(string? steamId = null)
        {
            ValidateDBRefresh();
            var userId = steamId ?? _currentUserService.SteamId;
            if (string.IsNullOrEmpty(userId))
                return null;

            return _userRepository.GetByKeys(userId);
        }

        public IEnumerable<GameEntity> GetUserGames(string? steamId = null)
        {
            Log.Logger.Information("Getting user games");
            return GetUser(steamId)?.UserGames?.Select(ug => ug.Game) ?? Enumerable.Empty<GameEntity>();
        }

        public void QueueAchievementsUpdate(bool force = false) => QueueAchievementsUpdate(_currentUserService.SteamId ?? string.Empty, force);

        public void QueueAchievementsUpdate(string steamId, bool force = false)
        {
            Log.Logger.Information("Queueing achievements update for SteamID: {SteamID}, forced: {Forced}", steamId, force);
            if (string.IsNullOrEmpty(steamId))
            {
                return;
            }

            var resyncInterval = force ? TimeSpan.Zero : AchievementsResyncInterval;
            var retryInterval = force ? TimeSpan.Zero : FailedSyncRetryInterval;

            _gameQueueService.Add(_userRepository.GetGamesToQueue(steamId, resyncInterval, retryInterval));
        }

        public void ReportAchievementsProgress(int totalGames, int currentGameCount, string lastGameName)
        {
            OnAchievementProgressUpdated?.Invoke(totalGames, currentGameCount, lastGameName);
        }

        public void AchievementsDataChanged()
        {
            Log.Logger.Information("Achievements data changed for SteamID: {SteamID}", _currentUserService.SteamId);
            _refreshRequired = true;
        }

        public string? GetUserId()
        {
            var steamId = _currentUserService.SteamId;
            Log.Logger.Information("Getting user ID: {SteamID}", steamId);
            return steamId;
        }
    }
}
