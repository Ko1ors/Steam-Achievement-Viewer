using Sav.Common.Models;
using Sav.Common.Services;
using Xunit;

namespace Sav.Tests
{
    public class DesktopCurrentUserServiceTests
    {
        private sealed class StubSettingsService : Sav.Common.Interfaces.ISettingsService
        {
            public UserSettings Settings { get; private set; } = new();

            public UserSettings Get() => Settings;

            public void Save(UserSettings settings) => Settings = settings;
        }

        [Fact]
        public void SteamId_ReadsFromSettings()
        {
            var settings = new StubSettingsService();
            var sut = new DesktopCurrentUserService(settings);

            Assert.Null(sut.SteamId);
            Assert.False(sut.IsAuthenticated);

            sut.SetCurrentUser(" 76561198000000001 ");

            Assert.Equal("76561198000000001", sut.SteamId);
            Assert.True(sut.IsAuthenticated);
            Assert.Equal("76561198000000001", settings.Settings.SteamID);
        }

        [Fact]
        public void SetCurrentUser_RejectsEmpty()
        {
            var sut = new DesktopCurrentUserService(new StubSettingsService());

            Assert.Throws<ArgumentException>(() => sut.SetCurrentUser(" "));
        }
    }
}
