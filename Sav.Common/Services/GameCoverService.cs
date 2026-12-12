using Newtonsoft.Json;
using Sav.Common.Logs;
using Sav.Common.Models.SteamApi;
using System.Collections.Concurrent;

namespace Sav.Common.Services
{
    /// <summary>
    /// Resolves store artwork for apps whose legacy <c>/steam/apps/{appId}/header.jpg</c> URL no
    /// longer exists. Newer Steam apps only publish artwork under hashed store_item_assets paths,
    /// and those URLs are only exposed by the store's appdetails endpoint.
    /// </summary>
    public class GameCoverService : IGameCoverService
    {
        private const string StoreAppDetailsUrl = "https://store.steampowered.com/api/appdetails?appids={0}&l=english&filters=basic";
        private const string AllowedAssetHost = "steamstatic.com";
        private static readonly TimeSpan SuccessCacheDuration = TimeSpan.FromHours(24);
        private static readonly TimeSpan FailureCacheDuration = TimeSpan.FromHours(1);

        private static readonly TimeSpan ResolveTimeout = TimeSpan.FromSeconds(5);

        private readonly ISteamApiClientService _steamApiClient;
        private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
        private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _pending = new();

        public GameCoverService(ISteamApiClientService steamApiClient)
        {
            _steamApiClient = steamApiClient;
        }

        public async Task<string?> GetCoverUrlAsync(string? appId)
        {
            if (!uint.TryParse(appId, out var parsedAppId))
                return null;

            var key = parsedAppId.ToString();
            if (_cache.TryGetValue(key, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
                return cached.Url;

            var pending = _pending.GetOrAdd(key, _ =>
                new Lazy<Task<string?>>(() => ResolveAndCacheAsync(key), LazyThreadSafetyMode.ExecutionAndPublication));
            try
            {
                return await pending.Value.WaitAsync(ResolveTimeout);
            }
            catch (TimeoutException)
            {
                return null;
            }
            finally
            {
                _pending.TryRemove(KeyValuePair.Create(key, pending));
            }
        }

        private async Task<string?> ResolveAndCacheAsync(string appId)
        {
            var coverUrl = await ResolveCoverUrlAsync(appId);
            var cacheDuration = coverUrl is null ? FailureCacheDuration : SuccessCacheDuration;
            _cache[appId] = new CacheEntry(coverUrl, DateTimeOffset.UtcNow.Add(cacheDuration));
            return coverUrl;
        }

        private async Task<string?> ResolveCoverUrlAsync(string appId)
        {
            var responseString = await _steamApiClient.SendGetRequest(string.Format(StoreAppDetailsUrl, appId), CancellationToken.None);
            if (string.IsNullOrWhiteSpace(responseString))
                return null;

            try
            {
                var response = JsonConvert.DeserializeObject<Dictionary<string, StoreAppDetailsResponse>>(responseString);
                if (response is null || !response.TryGetValue(appId, out var details) || details?.Success != true)
                    return null;

                var coverUrl = details.Data?.HeaderImage ?? details.Data?.CapsuleImage;
                return IsSteamAssetUrl(coverUrl) ? coverUrl : null;
            }
            catch (JsonException ex)
            {
                Log.Logger.Warning(ex, "Failed to parse store details for {AppID}", appId);
                return null;
            }
        }

        private static bool IsSteamAssetUrl(string? url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host.Equals(AllowedAssetHost, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith($".{AllowedAssetHost}", StringComparison.OrdinalIgnoreCase));

        private sealed record CacheEntry(string? Url, DateTimeOffset ExpiresAt);
    }
}
