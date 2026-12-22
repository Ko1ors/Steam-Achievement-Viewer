using Microsoft.AspNetCore.Mvc;
using Sav.Common;
using Sav.Common.Interfaces;
using Sav.Common.Models;
using Sav.Common.Models.DTOs;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;
using Sav.WebApp.Services;

namespace Sav.WebApp.Controllers
{
    [Route("api/[controller]")]
    public class SteamController : ExtendedControllerBase
    {
        private readonly ISteamService _steamService;
        private readonly IQueueService<UserGameEntity> _queueService;
        private readonly IGameAchievementsService _gameAchievementsService;
        private readonly IAchievementsSyncTrackerService _syncTracker;
        private readonly IUserEntityRepository _userRepository;
        private readonly AppMode _mode;
        private readonly LibraryRefreshService _libraryRefresh;

        public SteamController(ISteamService steamService, IQueueService<UserGameEntity> queueService,
            IGameAchievementsService gameAchievementsService, IAchievementsSyncTrackerService syncTracker,
            IUserEntityRepository userRepository, AppMode mode, LibraryRefreshService libraryRefresh)
        {
            _steamService = steamService;
            _queueService = queueService;
            _gameAchievementsService = gameAchievementsService;
            _syncTracker = syncTracker;
            _userRepository = userRepository;
            _mode = mode;
            _libraryRefresh = libraryRefresh;
        }

        [HttpGet("isLogged")]
        public IActionResult IsLogged()
        {
            return Ok(_steamService.IsLogged());
        }

        [HttpGet("currentUser")]
        public IActionResult GetCurrentUser()
        {
            return Ok(CreateCurrentUserDto());
        }

        /// <summary>
        /// Web visitors have no background updater, so the app asks for a refresh when it opens.
        /// Kept out of the profile request so reading a profile never calls Steam.
        /// </summary>
        [HttpPost("refreshIfStale")]
        public IActionResult RefreshIfStale()
        {
            if (_mode != AppMode.Web)
                return Ok(false);

            return Ok(_libraryRefresh.RequestRefreshIfStale(_steamService.GetUserId()));
        }

        /// <summary>
        /// Outcome of the caller's last automatic library refresh. Read-only: it explains why recent
        /// play is or is not queued when the host offers no log access. It only answers for the
        /// Steam ID the caller already sends.
        /// </summary>
        [HttpGet("refreshStatus")]
        public IActionResult GetRefreshStatus()
        {
            return Ok(_libraryRefresh.GetLastReport(_steamService.GetUserId()));
        }

        [HttpPost("currentUser")]
        public IActionResult SetCurrentUser([FromBody] SetCurrentUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.SteamId))
                return BadRequest("Steam ID is required.");

            var steamId = request.SteamId.Trim();
            _steamService.LoadProfile(steamId);
            return Ok(CreateCurrentUserDto(steamId));
        }

        private CurrentUserDto CreateCurrentUserDto(string? steamId = null)
        {
            steamId ??= _steamService.GetUserId();

            return new CurrentUserDto
            {
                AppMode = _mode.ToString(),
                IsLoggedIn = !string.IsNullOrWhiteSpace(steamId),
                SteamId = steamId,
                Profile = BuildProfile(steamId),
                QueueSize = _queueService.CountWhere(item => string.Equals(item.UserId, steamId, StringComparison.Ordinal)),
            };
        }

        private UserProfileDto? BuildProfile(string? steamId)
        {
            if (string.IsNullOrEmpty(steamId))
                return null;

            var user = _steamService.GetUser(steamId);
            if (user is null)
                return null;

            return new UserProfileDto(
                user,
                _gameAchievementsService.GetGamesCount(steamId),
                _gameAchievementsService.GetTotalAchievementsCount(steamId),
                _gameAchievementsService.GetCompletedAchievementsCount(steamId),
                _userRepository.GetUserLastSyncedAt(steamId));
        }

        [HttpGet("user")]
        public IActionResult GetUser()
        {
            return Ok(_steamService.GetUser());
        }

        [HttpGet("profile")]
        public IActionResult GetProfile([FromQuery] string? steamId)
        {
            return Ok(BuildProfile(steamId ?? _steamService.GetUserId()));
        }

        [HttpGet("userId")]
        public IActionResult GetUserId()
        {
            return Ok(_steamService.GetUserId());
        }

        [HttpGet("userGames")]
        public IActionResult GetUserGames()
        {
            return Ok(_steamService.GetUserGames());
        }

        [HttpPost("loadProfile")]
        public IActionResult LoadProfile([FromBody] string steamId)
        {
            _steamService.LoadProfile(steamId);
            return Ok();
        }

        [HttpPost("updateProfile")]
        public async Task<IActionResult> UpdateProfile([FromBody] string steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return BadRequest("Steam ID is required.");

            var result = await _steamService.TryUpdateProfileAsync(steamId.Trim());
            return Ok(result.ToString());
        }

        [HttpPost("updateGames")]
        public async Task<IActionResult> UpdateGames([FromBody] string steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return BadRequest("Steam ID is required.");

            var result = await _steamService.TryUpdateGamesAsync(steamId.Trim());
            if (result == GamesUpdateResult.Success)
                _libraryRefresh.MarkRefreshed(steamId);

            return Ok(result.ToString());
        }

        [HttpPost("queueAchievementsUpdate")]
        public IActionResult QueueAchievementsUpdate([FromQuery] bool force = false)
        {
            _steamService.QueueAchievementsUpdate(force);
            return Ok();
        }

        [HttpPost("saveSettings")]
        public IActionResult SaveSettingsInfo()
        {
            _steamService.SaveSettingsInfo();
            return Ok();
        }

        [HttpGet("queueSize")]
        public IActionResult GetQueueSize()
        {
            var steamId = _steamService.GetUserId();
            return Ok(_queueService.CountWhere(item => string.Equals(item.UserId, steamId, StringComparison.Ordinal)));
        }

        [HttpGet("syncProgress")]
        public IActionResult GetSyncProgress()
        {
            return Ok(_syncTracker.GetProgress(_steamService.GetUserId()));
        }

        [HttpGet("gameSyncStatus")]
        public async Task<IActionResult> GetGameSyncStatus([FromQuery] int page = 1, [FromQuery] int count = 25,
            [FromQuery] string? search = null, [FromQuery] string? status = null)
        {
            var steamId = _steamService.GetUserId();
            if (string.IsNullOrEmpty(steamId))
                return Ok(new GameSyncStatusPageDto());

            var result = await _userRepository.GetGameSyncStatusAsync(steamId, page, count, search, status);

            var progress = _syncTracker.GetProgress(steamId);
            result.IsRunning = progress.IsRunning;
            result.QueueSize = progress.QueueSize;

            return Ok(result);
        }
    }
}
