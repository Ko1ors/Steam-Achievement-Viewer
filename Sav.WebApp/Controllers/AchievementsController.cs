using Microsoft.AspNetCore.Mvc;
using Sav.Common.Models;
using Sav.Common.Services;

namespace Sav.WebApp.Controllers
{
    public class AchievementsController : ExtendedControllerBase
    {
        private readonly IGameAchievementsService _gameAchievementsService;

        public AchievementsController(IGameAchievementsService gameAchievementsService)
        {
            _gameAchievementsService = gameAchievementsService;
        }

        [HttpGet()]
        public IActionResult GetAllAchievements()
        {
            return Ok(_gameAchievementsService.GetAchievementComposites());
        }

        [HttpGet()]
        public IActionResult GetRarestAchievements([FromQuery] string? steamId, [FromQuery] int page = 1, [FromQuery] int count = 100)
        {
            return Ok(_gameAchievementsService.GetRarestAchievements(page, count, steamId));
        }

        [HttpGet()]
        public IActionResult GetLatestAchievements([FromQuery] string? steamId, [FromQuery] int page = 1, [FromQuery] int count = 100)
        {
            return Ok(_gameAchievementsService.GetLatestAchievements(page, count, steamId));
        }

        [HttpGet()]
        public async Task<IActionResult> GetAchievements([FromQuery] string? steamId, [FromQuery] string? appId, [FromQuery] bool locked = true,
            [FromQuery] bool excludeCompleted = false,
            [FromQuery] string? search = null, [FromQuery] AchievementSort sort = AchievementSort.GlobalRateDesc,
            [FromQuery] int page = 1, [FromQuery] int count = 50)
        {
            var query = new AchievementsQuery
            {
                AppId = string.IsNullOrWhiteSpace(appId) ? null : appId,
                LockedOnly = locked,
                ExcludeCompletedGames = excludeCompleted,
                Search = search,
                Sort = sort,
                Page = page,
                Count = count,
            };

            return Ok(await _gameAchievementsService.GetAchievementsPageAsync(steamId, query));
        }

        [HttpGet()]
        public IActionResult GetAchievementGames([FromQuery] string? steamId)
        {
            return Ok(_gameAchievementsService.GetAchievementGames(steamId));
        }

        [HttpGet()]
        public IActionResult GetCompletedAchievementsCount([FromQuery] string? steamId)
        {
            return Ok(_gameAchievementsService.GetCompletedAchievementsCount(steamId));
        }

        [HttpGet()]
        public IActionResult GetTotalAchievementsCount([FromQuery] string? steamId)
        {
            return Ok(_gameAchievementsService.GetTotalAchievementsCount(steamId));
        }
    }
}