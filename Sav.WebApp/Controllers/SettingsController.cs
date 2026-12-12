using Microsoft.AspNetCore.Mvc;
using Sav.Common;
using Sav.Common.Interfaces;
using Sav.Common.Models;
using Sav.Common.Models.DTOs;
using System.Text.RegularExpressions;

namespace Sav.WebApp.Controllers
{
    [Route("api/[controller]")]
    public class SettingsController : ExtendedControllerBase
    {
        private const int MaxAutoUpdateIntervalMinutes = 7 * 24 * 60;
        private const string InvalidSteamIdMessage = "Enter a valid Steam ID: 17 digits starting with 7656.";

        private static readonly Regex SteamId64Pattern = new("^7656\\d{13}$", RegexOptions.Compiled);

        private readonly ISettingsService _settingsService;
        private readonly ICurrentUserService _currentUserService;
        private readonly IConfiguration _configuration;

        public SettingsController(ISettingsService settingsService, ICurrentUserService currentUserService, IConfiguration configuration)
        {
            _settingsService = settingsService;
            _currentUserService = currentUserService;
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult GetSettings()
        {
            if (IsWebMode())
                return NotFound();

            return Ok(CreateDto(_settingsService.Get(), _currentUserService.SteamId));
        }

        [HttpPut]
        public IActionResult UpdateSettings([FromBody] UpdateSettingsRequest? request)
        {
            if (request is null)
                return BadRequest("Settings are required.");

            if (IsWebMode())
                return NotFound();

            var steamId = request.SteamId?.Trim();
            if (!string.IsNullOrEmpty(steamId) && !SteamId64Pattern.IsMatch(steamId))
                return BadRequest(InvalidSteamIdMessage);

            var settings = _settingsService.Get();
            var steamApiKey = request.SteamApiKey?.Trim();
            settings.SteamID = string.IsNullOrEmpty(steamId) ? null : steamId;
            settings.SteamApiKey = string.IsNullOrEmpty(steamApiKey) ? null : steamApiKey;
            settings.AutoUpdateIntervalMinutes = NormalizeInterval(request.AutoUpdateIntervalMinutes);

            _settingsService.Save(settings);

            return Ok(CreateDto(settings, _currentUserService.SteamId));
        }

        private static int NormalizeInterval(int minutes)
        {
            if (minutes < 1)
                return UserSettings.DefaultAutoUpdateIntervalMinutes;

            return Math.Min(minutes, MaxAutoUpdateIntervalMinutes);
        }

        private bool IsWebMode() => _configuration.GetValue<AppMode>("AppMode", AppMode.Desktop) == AppMode.Web;

        private SettingsDto CreateDto(UserSettings settings, string? requestSteamId)
        {
            return new SettingsDto
            {
                SteamId = settings.SteamID,
                SteamApiKey = settings.SteamApiKey,
                AutoUpdateIntervalMinutes = settings.AutoUpdateIntervalMinutes,
            };
        }
    }
}
