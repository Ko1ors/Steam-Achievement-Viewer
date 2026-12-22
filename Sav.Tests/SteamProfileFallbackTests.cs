using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sav.Common.Interfaces;
using Sav.Common.Mapping;
using Sav.Common.Models;
using Sav.Common.Models.SteamApi;
using Sav.Common.Repositories;
using Sav.Common.Services;
using Sav.Infrastructure;
using Sav.Infrastructure.Entities;
using System.Xml;
using Xunit;

namespace Sav.Tests;

/// <summary>
/// A profile refresh must survive an unavailable community XML feed. The hosted site lives on a
/// shared IIS host where that feed is throttled, and losing the profile step used to abort the whole
/// library refresh, so games played since the last sync were never queued.
/// </summary>
public class SteamProfileFallbackTests : IDisposable
{
    private const string UserId = "76561198000000001";

    private readonly SqliteConnection _connection;
    private readonly SteamContext _context;
    private readonly StubSteamApiClient _apiClient = new();
    private readonly StubCurrentUserService _currentUser = new();
    private readonly SteamService _service;

    public SteamProfileFallbackTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<SteamContext>()
            .UseSqlite(_connection)
            .UseLazyLoadingProxies()
            .Options;
        _context = new SteamContext(options);
        _context.Database.EnsureCreated();

        _context.Users.Add(ExistingUser());
        _context.SaveChanges();

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();
        var userRepository = new UserEntityRepository(mapper, _context);

        _service = new SteamService(
            new EmptyXmlClient(),
            _apiClient,
            new StubQueue(),
            mapper,
            userRepository,
            new GameEntityRepository(_context),
            new EntityRepository<UserGameEntity>(_context),
            _currentUser,
            new StubSettingsService());
    }

    [Fact]
    public async Task ProfileRefresh_CommunityXmlUnavailable_FallsBackToTheWebApi()
    {
        var result = await _service.TryUpdateProfileAsync(UserId);

        Assert.Equal(ProfileUpdateResult.Success, result);
        Assert.Equal(1, _apiClient.SummaryCalls);

        var saved = _context.Users.AsNoTracking().Single(u => u.SteamID64 == UserId);
        Assert.Equal("Fallback Name", saved.SteamID);
        Assert.Equal("online", saved.OnlineState);
        Assert.Equal(3, saved.VisibilityState);
        Assert.Equal("public", saved.PrivacyState);
        Assert.Equal("https://avatars.example/full.jpg", saved.AvatarFull);
        // The API timestamp is converted to host-local time, so compare against the same conversion.
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1337644800).LocalDateTime, saved.MemberSince);

        // Fields the Web API does not expose keep their stored values.
        Assert.Equal("Ukraine", saved.Location);
        Assert.Equal("https://frame.example/frame.png", saved.AvatarFrame);
        Assert.Equal("old headline", saved.Headline);

        Assert.Equal(UserId, _currentUser.SteamId);
    }

    [Fact]
    public async Task ProfileRefresh_PrivateProfileThroughTheApi_IsReportedAsPrivate()
    {
        _apiClient.VisibilityState = 1;

        var result = await _service.TryUpdateProfileAsync(UserId);

        Assert.Equal(ProfileUpdateResult.Private, result);
    }

    [Fact]
    public async Task ProfileRefresh_MissingApiKey_StillFails()
    {
        var service = new SteamService(
            new EmptyXmlClient(),
            _apiClient,
            new StubQueue(),
            new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>()).CreateMapper(),
            new UserEntityRepository(new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>()).CreateMapper(), _context),
            new GameEntityRepository(_context),
            new EntityRepository<UserGameEntity>(_context),
            _currentUser,
            new StubSettingsService { SteamApiKey = null });

        var result = await service.TryUpdateProfileAsync(UserId);

        Assert.Equal(ProfileUpdateResult.Failed, result);
        Assert.Equal(0, _apiClient.SummaryCalls);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private static UserEntity ExistingUser() => new()
    {
        SteamID64 = UserId,
        SteamID = "Old Name",
        OnlineState = "offline",
        StateMessage = "Offline",
        PrivacyState = "public",
        VisibilityState = 3,
        AvatarIcon = "icon.png",
        AvatarMedium = "medium.png",
        AvatarFull = "full.png",
        AvatarFrame = "https://frame.example/frame.png",
        TradeBanState = string.Empty,
        IsLimitedAccount = 0,
        CustomURL = "ko1ors",
        MemberSince = new DateTime(2000, 1, 1),
        HoursPlayed2Wk = 0,
        Headline = "old headline",
        Location = "Ukraine",
        Realname = string.Empty,
        Summary = string.Empty,
        Inserted = DateTime.UtcNow,
        Updated = DateTime.UtcNow,
    };

    /// <summary>Behaves like a throttled community feed: the request yields nothing.</summary>
    private sealed class EmptyXmlClient : IClientService<XmlDocument>
    {
        public Task<XmlDocument> SendGetRequest(string requestUrl) => Task.FromResult(new XmlDocument());
    }

    private sealed class StubSteamApiClient : ISteamApiClientService
    {
        public int SummaryCalls { get; private set; }

        public int VisibilityState { get; set; } = 3;

        public Task<IEnumerable<Game>> GetOwnedGamesAsync(string steamId, string steamApiKey) =>
            Task.FromResult(Enumerable.Empty<Game>());

        public Task<PlayerSummary?> GetPlayerSummaryAsync(string steamId, string steamApiKey)
        {
            SummaryCalls++;
            return Task.FromResult<PlayerSummary?>(new PlayerSummary
            {
                SteamId = steamId,
                PersonaName = "Fallback Name",
                Avatar = "https://avatars.example/icon.jpg",
                AvatarMedium = "https://avatars.example/medium.jpg",
                AvatarFull = "https://avatars.example/full.jpg",
                PersonaState = 1,
                CommunityVisibilityState = VisibilityState,
                TimeCreated = 1337644800,
            });
        }

        public Task<string> SendGetRequest(string requestUrl) => Task.FromResult(string.Empty);

        public string? LastOwnedGamesSample => null;

        public Task<string> SendGetRequest(string requestUrl, CancellationToken cancellationToken) =>
            Task.FromResult(string.Empty);
    }

    private sealed class StubCurrentUserService : ICurrentUserService
    {
        public string? SteamId { get; private set; }

        public bool IsAuthenticated => SteamId is not null;

        public void SetCurrentUser(string steamId) => SteamId = steamId;
    }

    private sealed class StubSettingsService : ISettingsService
    {
        public string? SteamApiKey { get; init; } = "test-key";

        public UserSettings Get() => new() { SteamApiKey = SteamApiKey };

        public void Save(UserSettings settings) { }
    }

    private sealed class StubQueue : IQueueService<UserGameEntity>
    {
        public int Size => 0;

        public int CountWhere(Func<UserGameEntity, bool> predicate) => 0;

        public void Add(UserGameEntity item) { }

        public void Add(IEnumerable<UserGameEntity> items) { }

        public UserGameEntity? Get(bool removeFromQueue = true) => null;

        public IEnumerable<UserGameEntity?> Get(int count) => Array.Empty<UserGameEntity?>();

        public IEnumerable<UserGameEntity?> GetAll() => Array.Empty<UserGameEntity?>();
    }
}
