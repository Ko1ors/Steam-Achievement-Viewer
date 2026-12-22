using Newtonsoft.Json;
using Sav.Common.Logs;
using Sav.Common.Models.SteamApi;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Sav.Common.Services
{
    public class SteamApiClientService : ISteamApiClientService
    {
        public static readonly string SteamApiBaseUrl = "https://api.steampowered.com";
        public static readonly string SteamApiGetOwnedGames = "/IPlayerService/GetOwnedGames/v0001/?key={0}&steamid={1}&format=json&include_appinfo=1&include_played_free_games=1&skip_unvetted_apps=0&format=json";
        public static readonly string SteamApiGetPlayerSummaries = "/ISteamUser/GetPlayerSummaries/v0002/?key={0}&steamids={1}&format=json";
        private static string ApiKeyParameterPattern = @"(?<=\bkey=)[^&]*";

        /// <summary>First few hundred characters of the last owned-games response, for diagnosis.</summary>
        public string? LastOwnedGamesSample { get; private set; }


        public async Task<IEnumerable<Game>> GetOwnedGamesAsync(string steamId, string steamApiKey)
        {
            var defaultResult = Enumerable.Empty<Game>();
            try
            {
                var requestUrl = string.Format(SteamApiGetOwnedGames, steamApiKey, steamId);
                var responseString = await SendGetRequest(SteamApiBaseUrl + requestUrl);
                if (string.IsNullOrWhiteSpace(responseString))
                    return defaultResult;

                var response = JsonConvert.DeserializeObject<GetOwnedGamesResponse>(responseString);

                // Keep a short raw sample: a response without play dates would otherwise look like a
                // successfully refreshed library while every report stays stale.
                LastOwnedGamesSample = responseString.Length > 300 ? responseString.Substring(0, 300) : responseString;

                if (response.Response == null)
                    return defaultResult;
                foreach (var game in response.Response.Games)
                {
                    game.HoursOnRecord = FormatHours(game.PlaytimeForeverMinutes);
                    game.HoursLast2Weeks = game.PlaytimeTwoWeeksMinutes is int twoWeeksMinutes ? FormatHours(twoWeeksMinutes) : null;
                    game.LastPlayedAt = game.LastPlayedUnixTime > 0 ? DateTimeOffset.FromUnixTimeSeconds(game.LastPlayedUnixTime).LocalDateTime : null;
                    game.StoreLink = $"https://store.steampowered.com/app/{game.AppID}";
                    if (game.HasCommunityVisibleStats)
                    {
                        game.GlobalStatsLink = $"https://steamcommunity.com/stats/{game.AppID}/achievements";
                        game.StatsLink = $"https://steamcommunity.com/profiles/{steamId}/stats/{game.AppID}";
                    }
                    game.Logo = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{game.AppID}/capsule_184x69.jpg ";
                }

                return response.Response.Games;
            }
            catch (Exception ex)
            {
                Log.Logger.Error(ex, "Failed to get owned games for {SteamId}", steamId);
                return Enumerable.Empty<Game>();
            }
        }

        /// <summary>
        /// Reads the public profile of one account from the Steam Web API. The community XML feed
        /// is throttled or blocked for some hosts, so this keeps a profile refresh possible.
        /// </summary>
        public async Task<PlayerSummary?> GetPlayerSummaryAsync(string steamId, string steamApiKey)
        {
            try
            {
                var requestUrl = string.Format(SteamApiGetPlayerSummaries, steamApiKey, steamId);
                var responseString = await SendGetRequest(SteamApiBaseUrl + requestUrl);
                if (string.IsNullOrWhiteSpace(responseString))
                    return null;

                var response = JsonConvert.DeserializeObject<GetPlayerSummariesResponse>(responseString);
                return response?.Response?.Players?.FirstOrDefault();
            }
            catch (Exception ex)
            {
                Log.Logger.Error(ex, "Failed to get the player summary for {SteamId}", steamId);
                return null;
            }
        }

        private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };
        public Task<string> SendGetRequest(string requestUrl) => SendGetRequest(requestUrl, CancellationToken.None);

        public async Task<string> SendGetRequest(string requestUrl, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await HttpClient.GetAsync(requestUrl, cancellationToken);
                response.EnsureSuccessStatusCode();
                Log.Logger.Information("Request successful, {RequestUrl}", Regex.Replace(requestUrl, ApiKeyParameterPattern, "***"));
                return await response.Content.ReadAsStringAsync(cancellationToken);

            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                Log.Logger.Error(e, "Failed to request {RequestUrl}", Regex.Replace(requestUrl, ApiKeyParameterPattern, "***"));
                return string.Empty;
            }
        }

        private static string FormatHours(int minutes) =>
            (minutes / 60d).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
