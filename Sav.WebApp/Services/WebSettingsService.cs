using Sav.Common.Interfaces;
using Sav.Common.Models;

namespace Sav.WebApp.Services;

public sealed class WebSettingsService(IConfiguration configuration) : ISettingsService
{
    public UserSettings Get() => new()
    {
        SteamApiKey = configuration["Steam:ApiKey"]?.Trim()
    };

    public void Save(UserSettings settings) =>
        throw new NotSupportedException("Web settings are managed by the host.");
}
