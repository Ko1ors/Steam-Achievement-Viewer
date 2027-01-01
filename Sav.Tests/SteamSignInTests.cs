using System.Net;
using System.Net.Http.Json;
using AspNet.Security.OpenId.Steam;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Sav.WebApp.Services;
using Xunit;

namespace Sav.Tests;

public class SteamSignInTests
{
    [Theory]
    [InlineData("id_res", true, true, "claimed_id,return_to", "76561198000000001")]
    [InlineData("id_res", false, true, "claimed_id,return_to", null)]
    [InlineData("id_res", true, false, "claimed_id,return_to", null)]
    [InlineData("id_res", true, true, "return_to", null)]
    [InlineData("cancel", true, true, "", null)]
    public async Task OnlyVerifiedSignInReturnsAnIdForTheInitiatingAttempt(
        string mode, bool valid, bool sendCookie, string signed, string? expected)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSteamSignIn();
        builder.Services.Configure<SteamAuthenticationOptions>(SteamAuthenticationDefaults.AuthenticationScheme,
            options => options.Backchannel = new HttpClient(new SteamStub(valid)));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.MapSteamSignIn();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(app.Urls.Single())
        };
        var attempt = Guid.NewGuid();
        var challenge = await client.GetAsync($"/api/steam/sign-in/{attempt}");
        var redirect = challenge.Headers.Location!;
        Assert.Equal("https://steamcommunity.com/openid/login", redirect.GetLeftPart(UriPartial.Path));
        var callback = QueryHelpers.ParseQuery(redirect.Query)["openid.return_to"].ToString();
        var url = QueryHelpers.AddQueryString(callback, new Dictionary<string, string?>
        {
            ["openid.ns"] = "http://specs.openid.net/auth/2.0",
            ["openid.mode"] = mode,
            ["openid.signed"] = signed,
            ["openid.return_to"] = callback,
            ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000001"
        });
        if (sendCookie)
            client.DefaultRequestHeaders.Add("Cookie", challenge.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);

        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Auth?steam=return", response.Headers.Location?.OriginalString);
        Task<HttpResponseMessage> Poll(Guid id) =>
            client.PostAsJsonAsync("/api/steam/sign-in/result", new { attempt = id });

        Assert.Equal(HttpStatusCode.NoContent, (await Poll(Guid.NewGuid())).StatusCode);
        var result = await Poll(attempt);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(expected, (await result.Content.ReadFromJsonAsync<Dictionary<string, string?>>())!["steamId"]);
        Assert.Equal(HttpStatusCode.NoContent, (await Poll(attempt)).StatusCode);
    }

    private sealed class SteamStub(bool valid) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://steamcommunity.com/openid/login", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:" + (valid ? "true" : "false") + "\n")
            });
        }
    }
}
