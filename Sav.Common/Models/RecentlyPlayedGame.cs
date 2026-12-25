using System.Text.Json.Serialization;

namespace Sav.Common.Models
{
    public enum PlayDateSource
    {
        Steam = 0,

        TwoWeekPlaytime = 1,

        Detected = 2,

        None = 3,
    }

    public class RecentlyPlayedGame
    {
        public string AppID { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? GameIcon { get; set; }

        public string? Logo { get; set; }

        public string? GameLogoSmall { get; set; }

        public string? StoreLink { get; set; }

        public string? HoursOnRecord { get; set; }

        public string? HoursLast2Weeks { get; set; }

        public DateTime? LastPlayedAt { get; set; }

        public DateTime? PlayDetectedAt { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public PlayDateSource PlayDateSource { get; set; }

        public int EarnedCount { get; set; }

        public int TotalCount { get; set; }

        public IReadOnlyList<RemainingAchievement> NextAchievements { get; set; } = Array.Empty<RemainingAchievement>();
    }

    public class RemainingAchievement
    {
        public string Apiname { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string Description { get; set; } = null!;

        public string IconClosed { get; set; } = null!;

        public float Percent { get; set; }
    }
}
