using Microsoft.Extensions.Primitives;
using Sav.Common.Interfaces;
using Sav.Common.Logs;

namespace Sav.WebApp.Services
{
    // Web identity is intentionally only a request-scoped adapter. When Steam sign-in cookies are
    // introduced, resolve SteamId from the authenticated claim here instead of the header.
    public class RequestCurrentUserService : ICurrentUserService
    {
        public const string SteamIdHeaderName = "X-Steam-Id";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private string? _steamIdOverride;

        public RequestCurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string? SteamId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_steamIdOverride))
                    return _steamIdOverride;

                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext is null)
                    return null;

                var header = GetHeaderValue(httpContext.Request.Headers, SteamIdHeaderName);
                if (!string.IsNullOrWhiteSpace(header))
                    return header.Trim();

                var query = GetHeaderValue(httpContext.Request.Query, "steamId");
                return string.IsNullOrWhiteSpace(query) ? null : query.Trim();
            }
        }

        public bool IsAuthenticated => SteamId is not null;

        public void SetCurrentUser(string steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                throw new ArgumentException("Steam ID cannot be empty.", nameof(steamId));

            _steamIdOverride = steamId.Trim();
            Log.Logger.Information("Request current user set to {SteamID}", _steamIdOverride);
        }

        private static string? GetHeaderValue(IHeaderDictionary headers, string name)
        {
            return headers.TryGetValue(name, out var value) ? value.ToString() : null;
        }

        private static string? GetHeaderValue(IQueryCollection query, string name)
        {
            return query.TryGetValue(name, out StringValues value) ? value.ToString() : null;
        }
    }
}
