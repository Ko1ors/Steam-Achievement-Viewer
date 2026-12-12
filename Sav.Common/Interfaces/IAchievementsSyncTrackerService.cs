using Sav.Common.Models;

namespace Sav.Common.Interfaces
{
    public interface IAchievementsSyncTrackerService
    {
        AchievementsSyncProgress GetProgress(string? steamId);

        AchievementsSyncProgress GetProgress();

        void OnGameProcessingStarted(string? steamId);

        void OnGameProcessed(string? steamId, string? gameName);

        void OnGameProcessingFailed(string? steamId);
    }
}
