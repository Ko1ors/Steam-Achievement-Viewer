using System.Security.Claims;
using System.Text.RegularExpressions;
using AspNet.Security.OpenId;
using AspNet.Security.OpenId.Steam;
using ElectronNET.API;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace Sav.WebApp.Services;

public static class SteamSignIn
{
    private const string Attempt = "attempt";
    private const string Path = "/api/steam/sign-in";

    public static void AddSteamSignIn(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddAuthentication().AddCookie().AddSteam(options =>
        {
            options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.CallbackPath = Path + "/callback";
            options.Configuration = new OpenIdAuthenticationConfiguration
            {
                AuthenticationEndpoint = "https://steamcommunity.com/openid/login"
            };
            options.Attributes.Clear();
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Events.OnTicketReceived = context =>
            {
                context.HandleResponse();
                var identifier = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var signed = context.Request.Query["openid.signed"].ToString().Split(',');
                var steamId = signed.Contains("claimed_id") && signed.Contains("return_to")
                    ? ParseSteamId(identifier) : null;
                return FinishAsync(context.HttpContext, context.Properties, steamId);
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                var state = context.Request.Query["state"].ToString();
                var properties = options.StateDataFormat?.Unprotect(state);
                return FinishAsync(context.HttpContext, properties, null);
            };
        });
    }

    public static void MapSteamSignIn(this WebApplication app)
    {
        app.MapGet(Path + "/{attempt:guid}", (Guid attempt) =>
        {
            var properties = new AuthenticationProperties { RedirectUri = "/Auth" };
            properties.Items[Attempt] = attempt.ToString();
            return Results.Challenge(properties, [SteamAuthenticationDefaults.AuthenticationScheme]);
        });

        app.MapPost(Path + "/result", (SignInRequest request, IMemoryCache cache) =>
        {
            if (!cache.TryGetValue(request.Attempt, out string? steamId))
                return Results.NoContent();

            cache.Remove(request.Attempt);
            return Results.Ok(new { steamId });
        });

        if (HybridSupport.IsElectronActive)
        {
            app.MapPost(Path + "/open", async (SignInRequest request, HttpContext context) =>
            {
                var origin = $"http://localhost:{context.Connection.LocalPort}";
                if (context.Request.Headers.Origin != origin)
                    return Results.StatusCode(StatusCodes.Status403Forbidden);

                await Electron.Shell.OpenExternalAsync($"{origin}{Path}/{request.Attempt}");
                return Results.NoContent();
            });
        }
    }

    public record SignInRequest(Guid Attempt);

    private static string? ParseSteamId(string? identifier)
    {
        var match = Regex.Match(identifier ?? "", @"\Ahttps://steamcommunity\.com/openid/id/(7656[0-9]{13})\z");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static Task FinishAsync(HttpContext context, AuthenticationProperties? properties, string? steamId)
    {
        if (properties != null && properties.Items.TryGetValue(Attempt, out var value) && Guid.TryParse(value, out var attempt))
            context.RequestServices.GetRequiredService<IMemoryCache>().Set(attempt, steamId, TimeSpan.FromMinutes(10));

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!HybridSupport.IsElectronActive)
        {
            context.Response.Redirect("/Auth?steam=return");
            return Task.CompletedTask;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        var message = steamId == null
            ? "Steam sign-in was cancelled or failed. Return to SAV to try again."
            : "Steam sign-in complete. You can close this tab and return to SAV.";
        return context.Response.WriteAsync($"""
            <!doctype html><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Steam Achievement Viewer</title>
            <body style="background:#101116;color:#f5f5fb;font:18px system-ui;text-align:center;padding:15vh 1rem">
            <p>{message}</p><script>window.close()</script>
            """);
    }
}
