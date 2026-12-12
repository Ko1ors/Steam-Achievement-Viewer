using Sav.Common.Interfaces;
using Sav.Common.Services;
using Sav.Infrastructure.Entities;
using Xunit;

namespace Sav.Tests
{
    public class AchievementsSyncTrackerServiceTests
    {
        private const string UserA = "76561198000000001";
        private const string UserB = "76561198000000002";

        private static AchievementsSyncTrackerService CreateTracker(out QueueService<UserGameEntity> queue)
        {
            queue = new QueueService<UserGameEntity>(userGame => $"{userGame.UserId}:{userGame.AppID}");
            return new AchievementsSyncTrackerService(queue);
        }

        private static UserGameEntity MakeUserGame(string userId, string appId) => new()
        {
            UserId = userId,
            AppID = appId,
            StatsLink = $"https://steamcommunity.com/profiles/{userId}/stats/{appId}"
        };

        [Fact]
        public void GetProgress_IsPerUser()
        {
            var tracker = CreateTracker(out var queue);
            queue.Add(MakeUserGame(UserA, "10"));
            queue.Add(MakeUserGame(UserA, "20"));
            queue.Add(MakeUserGame(UserB, "10"));

            tracker.OnGameProcessingStarted(UserA);
            tracker.OnGameProcessingStarted(UserB);

            var progressA = tracker.GetProgress(UserA);
            var progressB = tracker.GetProgress(UserB);

            Assert.Equal(UserA, progressA.SteamId);
            Assert.True(progressA.IsRunning);
            Assert.Equal(2, progressA.QueueSize);
            Assert.Equal(UserB, progressB.SteamId);
            Assert.Equal(1, progressB.QueueSize);
            Assert.NotEqual(progressA.QueueSize, progressB.QueueSize);
        }

        [Fact]
        public void GetProgress_WithoutSteamId_AggregatesAllUsers()
        {
            var tracker = CreateTracker(out var queue);
            queue.Add(MakeUserGame(UserA, "10"));
            queue.Add(MakeUserGame(UserB, "10"));

            tracker.OnGameProcessingStarted(UserA);
            tracker.OnGameProcessingStarted(UserB);
            tracker.OnGameProcessed(UserA, "Game A");

            var progress = tracker.GetProgress();

            Assert.Null(progress.SteamId);
            Assert.Equal(2, progress.QueueSize);
            Assert.Equal(1, progress.ProcessedGames);
            Assert.Equal("Game A", progress.LastGameName);
        }

        [Fact]
        public void OnGameProcessed_CompletesOnlyThatUser()
        {
            var tracker = CreateTracker(out _);

            tracker.OnGameProcessingStarted(UserA);
            tracker.OnGameProcessingStarted(UserB);
            tracker.OnGameProcessed(UserA, "Game A");

            var progressA = tracker.GetProgress(UserA);
            var progressB = tracker.GetProgress(UserB);

            Assert.False(progressA.IsRunning);
            Assert.Equal(1, progressA.ProcessedGames);
            Assert.True(progressB.IsRunning);
            Assert.Equal(0, progressB.ProcessedGames);
        }

        [Fact]
        public void Queue_CountWhere_FiltersByUser()
        {
            var queue = new QueueService<UserGameEntity>(userGame => $"{userGame.UserId}:{userGame.AppID}");
            queue.Add(MakeUserGame(UserA, "10"));
            queue.Add(MakeUserGame(UserA, "20"));
            queue.Add(MakeUserGame(UserB, "10"));
            queue.Add(MakeUserGame(UserB, "10"));

            Assert.Equal(3, queue.Size);
            Assert.Equal(2, queue.CountWhere(item => item.UserId == UserA));
            Assert.Equal(1, queue.CountWhere(item => item.UserId == UserB));
        }
    }
}
