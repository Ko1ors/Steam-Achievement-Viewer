using Sav.Infrastructure.Entities;

namespace Sav.Common.Services
{
    public delegate void AchievementProgressUpdatedDelegate(int totalGames, int currentGameCount, string lastGameName);

    public enum ProfileUpdateResult
    {
        Success,
        NotFound,
        Private,
        Failed
    }

    public enum GamesUpdateResult
    {
        Success,
        MissingApiKey,
        Failed
    }

    public interface ISteamService
    {
        public event AchievementProgressUpdatedDelegate OnAchievementProgressUpdated;

        /// <summary>Where the last game-list refresh read from: "webapi", "xml", or null when it failed.</summary>
        string? LastGamesSource { get; }

        /// <summary>Games returned by the last game-list refresh.</summary>
        int LastGamesCount { get; }

        /// <summary>Failure detail of the last game-list refresh, when it did not succeed.</summary>
        string? LastGamesError { get; }

        /// <summary>Refreshed games that carried a last-played date.</summary>
        int LastGamesWithPlayDates { get; }

        /// <summary>Games whose recorded playtime grew during the last game-list refresh.</summary>
        int LastGamesPlayedSinceRefresh { get; }

        /// <summary>Newest last-played date the last refresh received from Steam.</summary>
        DateTime? LastGamesMaxPlayedAt { get; }

        public void ReportAchievementsProgress(int totalGames, int currentGameCount, string lastGameName);

        public void AchievementsDataChanged();

        public UserEntity GetUser(string? steamId = null);

        public string? GetUserId();

        public IEnumerable<GameEntity> GetUserGames(string? steamId = null);

        public void QueueAchievementsUpdate(bool force = false);

        public void QueueAchievementsUpdate(string steamId, bool force = false);

        bool IsLogged();

        Task<bool> UpdateProfileAsync(string steamID);

        Task<ProfileUpdateResult> TryUpdateProfileAsync(string steamID);

        Task<bool> UpdateGamesAsync(string steamID);

        Task<GamesUpdateResult> TryUpdateGamesAsync(string steamID);

        void LoadProfile(string steamID);

        void SaveSettingsInfo();

    }
}
