using Sav.Common.Models;
using Sav.Infrastructure.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Sav.Common.Services
{
    public interface IGameAchievementsService
    {
        IEnumerable<AchievementComposite> GetAchievementComposites();

        IEnumerable<AchievementComposite> GetRarestAchievements(int page = 1, int count = 100, string? steamId = null);

        IEnumerable<AchievementComposite> GetLatestAchievements(int page = 1, int count = 100, string? steamId = null);

        IEnumerable<AchievementComposite> GetClosestAchievements(string? steamId, int take = 25, int skip = 0);

        IEnumerable<AchievementComposite> GetGameClosestAchievements(string? steamId, string appid);

        IEnumerable<CompletionGameComposite> GetEasiestGamesToComplete(string? steamId, int page = 1, int count = 100);

        Task<PagedResult<CompletionGameComposite>> GetPagedEasiestGamesToCompleteAsync(string? steamId, int page = 1, int count = 100);

        IEnumerable<GameEntity> GetIncompleteGames(string? steamId, int take = 25, int skip = 0);

        Task<PagedResult<CompletedGameComposite>> GetPagedCompletedGamesAsync(string? steamId, int take = 25, int skip = 0);

        IReadOnlyList<RecentlyPlayedGame> GetRecentlyPlayedGames(string? steamId, int take = 6);

        int GetCompletedAchievementsCount(string? steamId = null);

        int GetGamesCount(string? steamId = null);

        int GetTotalAchievementsCount(string? steamId = null);

        Task<AchievementsPage> GetAchievementsPageAsync(string? steamId, AchievementsQuery query);

        Task<GameDetails?> GetGameDetailsAsync(string? steamId, string appId);

        IEnumerable<AchievementGameOption> GetAchievementGames(string? steamId);
    }
}
