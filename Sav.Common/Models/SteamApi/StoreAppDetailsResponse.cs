using Newtonsoft.Json;

namespace Sav.Common.Models.SteamApi
{
    public class StoreAppDetailsResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("data")]
        public StoreAppDetails? Data { get; set; }
    }

    public class StoreAppDetails
    {
        [JsonProperty("header_image")]
        public string? HeaderImage { get; set; }

        [JsonProperty("capsule_image")]
        public string? CapsuleImage { get; set; }
    }
}
