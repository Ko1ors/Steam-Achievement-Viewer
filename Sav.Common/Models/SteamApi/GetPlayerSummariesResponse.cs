using Newtonsoft.Json;

namespace Sav.Common.Models.SteamApi
{
    /// <summary>
    /// Response of <c>ISteamUser/GetPlayerSummaries</c>. Used as the fallback source for a public
    /// profile when the community XML feed is unavailable.
    /// </summary>
    public class GetPlayerSummariesResponse
    {
        [JsonProperty("response")]
        public PlayerSummariesResponse Response { get; set; }
    }

    public class PlayerSummariesResponse
    {
        [JsonProperty("players")]
        public List<PlayerSummary> Players { get; set; }
    }

    public class PlayerSummary
    {
        [JsonProperty("steamid")]
        public string SteamId { get; set; }

        [JsonProperty("personaname")]
        public string PersonaName { get; set; }

        [JsonProperty("profileurl")]
        public string ProfileUrl { get; set; }

        [JsonProperty("avatar")]
        public string Avatar { get; set; }

        [JsonProperty("avatarmedium")]
        public string AvatarMedium { get; set; }

        [JsonProperty("avatarfull")]
        public string AvatarFull { get; set; }

        /// <summary>0 offline, 1 online, 2 busy, 3 away, 4 snooze, 5 looking to trade, 6 looking to play.</summary>
        [JsonProperty("personastate")]
        public int PersonaState { get; set; }

        /// <summary>1 private, 2 friends only, 3 public.</summary>
        [JsonProperty("communityvisibilitystate")]
        public int CommunityVisibilityState { get; set; }

        [JsonProperty("profilestate")]
        public int? ProfileState { get; set; }

        [JsonProperty("timecreated")]
        public long? TimeCreated { get; set; }

        [JsonProperty("loccountrycode")]
        public string CountryCode { get; set; }
    }
}
