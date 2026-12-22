using Sav.Common.Models.SteamApi;

namespace Sav.Common.Services
{
    public interface ISteamApiClientService : IClientService<string>
    {
        public Task<IEnumerable<Game>> GetOwnedGamesAsync(string steamId, string steamApiKey);

        /// <summary>
        /// Public profile fields of one account. Used when the community XML feed is unavailable.
        /// </summary>
        public Task<PlayerSummary?> GetPlayerSummaryAsync(string steamId, string steamApiKey);

        /// <summary>First few hundred characters of the last owned-games response, for diagnosis.</summary>
        string? LastOwnedGamesSample { get; }

        public Task<string> SendGetRequest(string requestUrl, CancellationToken cancellationToken);
    }
}
