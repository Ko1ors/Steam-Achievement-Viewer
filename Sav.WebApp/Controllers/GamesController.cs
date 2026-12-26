using Microsoft.AspNetCore.Mvc;
using Sav.Common.Models.DTOs;
using Sav.Common.Services;

namespace Sav.WebApp.Controllers
{
    public class GamesController : ExtendedControllerBase
    {
        private readonly IGameAchievementsService _gameAchievementsService;
        private readonly IGameCoverService _gameCoverService;

        public GamesController(IGameAchievementsService gameAchievementsService, IGameCoverService gameCoverService)
        {
            _gameAchievementsService = gameAchievementsService;
            _gameCoverService = gameCoverService;
        }

        [HttpGet]
        public async Task<IActionResult> GetGameDetails([FromQuery] string? steamId, string appId)
        {
            var game = await _gameAchievementsService.GetGameDetailsAsync(steamId, appId);
            return game == null ? NotFound() : Ok(game);
        }

        [HttpGet]
        public async Task<IActionResult> GetGameCover([FromQuery] string? appid)
        {
            var coverUrl = await _gameCoverService.GetCoverUrlAsync(appid);
            if (coverUrl is null)
                return NotFound();

            return Redirect(coverUrl);
        }

        [HttpGet]
        public async Task<IActionResult> GetCompletedGames([FromQuery] string? steamId, int take = 25, int skip = 0)
        {
            return Ok(await _gameAchievementsService.GetPagedCompletedGamesAsync(steamId, take, skip));
        }

        [HttpGet]
        public IActionResult GetRecentlyPlayedGames([FromQuery] string? steamId, int take = 6)
        {
            return Ok(_gameAchievementsService.GetRecentlyPlayedGames(steamId, take));
        }

        [HttpGet]
        public IActionResult GetIncompleteGames([FromQuery] string? steamId, int take = 25, int skip = 0)
        {
            return Ok(_gameAchievementsService.GetIncompleteGames(steamId, take, skip).Select(g => new GameDto(g)));
        }

        [HttpGet]
        public IActionResult GetGameClosestAchievements([FromQuery] string? steamId, string appid)
        {
            return Ok(_gameAchievementsService.GetGameClosestAchievements(steamId, appid));
        }

        [HttpGet]
        public IActionResult GetClosestAchievements([FromQuery] string? steamId, int take = 25, int skip = 0)
        {
            return Ok(_gameAchievementsService.GetClosestAchievements(steamId, take, skip));
        }

        [HttpGet()]
        public IActionResult GetEasiestGamesToComplete([FromQuery] string? steamId, [FromQuery] int page = 1, [FromQuery] int count = 100)
        {
            return Ok(_gameAchievementsService.GetEasiestGamesToComplete(steamId, page, count));
        }

        [HttpGet()]
        public async Task<IActionResult> GetPagedEasiestGamesToCompleteAsync([FromQuery] string? steamId, [FromQuery] int page = 1, [FromQuery] int count = 100)
        {
            return Ok(await _gameAchievementsService.GetPagedEasiestGamesToCompleteAsync(steamId, page, count));
        }
    }
}
