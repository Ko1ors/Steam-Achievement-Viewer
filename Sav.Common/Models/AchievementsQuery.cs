namespace Sav.Common.Models
{
    public enum AchievementSort
    {
        GlobalRateDesc = 0,
        GlobalRateAsc = 1,
        NewestFirst = 2,
        OldestFirst = 3,
        NameAsc = 4
    }

    public class AchievementsQuery
    {
        public string? AppId { get; set; }

        public bool LockedOnly { get; set; } = true;

        public bool ExcludeCompletedGames { get; set; }

        public string? Search { get; set; }

        public AchievementSort Sort { get; set; } = AchievementSort.GlobalRateDesc;

        public int Page { get; set; } = 1;

        public int Count { get; set; } = 50;
    }

    public class AchievementsPage
    {
        public IEnumerable<AchievementComposite> Items { get; set; } = Enumerable.Empty<AchievementComposite>();

        public int Page { get; set; }

        public int Count { get; set; }

        public int TotalCount { get; set; }

        public int EarnedCount { get; set; }

        public int TotalAchievements { get; set; }
    }

    public class AchievementGameOption
    {
        public string AppID { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? GameIcon { get; set; }

        public string? Logo { get; set; }

        public string? GameLogoSmall { get; set; }

        public int EarnedCount { get; set; }

        public int TotalCount { get; set; }

        public bool IsCompleted { get; set; }
    }
}
