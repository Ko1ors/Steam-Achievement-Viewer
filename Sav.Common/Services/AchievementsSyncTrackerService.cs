using Sav.Common.Interfaces;
using Sav.Common.Models;
using Sav.Infrastructure.Entities;
using System;
using System.Collections.Generic;

namespace Sav.Common.Services
{
    public class AchievementsSyncTrackerService : IAchievementsSyncTrackerService
    {
        private readonly object _lock = new();
        private readonly IQueueService<UserGameEntity> _queueService;
        private readonly Dictionary<string, TrackerState> _states = new(StringComparer.Ordinal);

        public AchievementsSyncTrackerService(IQueueService<UserGameEntity> queueService)
        {
            _queueService = queueService;
        }

        public AchievementsSyncProgress GetProgress(string? steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return new AchievementsSyncProgress();

            lock (_lock)
            {
                var queued = CountQueuedForUser(steamId);
                // A new batch may be waiting behind another user before any worker picks it up.
                if (!_states.TryGetValue(steamId, out var state) || (!state.IsRunning && queued > 0))
                    state = new TrackerState { SteamId = steamId, TotalGames = queued };

                return ToProgress(state, queued);
            }
        }

        public AchievementsSyncProgress GetProgress()
        {
            lock (_lock)
            {
                var total = new TrackerState();
                foreach (var pair in _states)
                    Merge(total, pair.Value);

                return ToProgress(total, _queueService.Size);
            }
        }

        public void OnGameProcessingStarted(string? steamId)
        {
            lock (_lock)
            {
                var state = GetOrCreateState(steamId);
                if (!state.IsRunning)
                {
                    state.IsRunning = true;
                    state.ProcessedGames = 0;
                    state.TotalGames = CountQueuedForUser(steamId) + 1;
                    state.LastGameName = null;
                    state.StartedAt = DateTime.Now;
                    state.FinishedAt = null;
                }

                state.ActiveWorkers++;
                state.TotalGames = Math.Max(state.TotalGames, state.ProcessedGames + state.ActiveWorkers + CountQueuedForUser(steamId));
            }
        }

        public void OnGameProcessed(string? steamId, string? gameName)
        {
            lock (_lock)
            {
                var state = GetOrCreateState(steamId);
                state.ProcessedGames++;
                if (!string.IsNullOrWhiteSpace(gameName))
                    state.LastGameName = gameName;

                CompleteGame(state, steamId);
            }
        }

        public void OnGameProcessingFailed(string? steamId)
        {
            lock (_lock)
            {
                var state = GetOrCreateState(steamId);
                CompleteGame(state, steamId);
            }
        }

        private TrackerState GetOrCreateState(string? steamId)
        {
            var key = string.IsNullOrWhiteSpace(steamId) ? string.Empty : steamId;
            if (!_states.TryGetValue(key, out var state))
            {
                state = new TrackerState { SteamId = string.IsNullOrWhiteSpace(steamId) ? null : steamId };
                _states[key] = state;
            }

            return state;
        }

        private void CompleteGame(TrackerState state, string? steamId)
        {
            state.ActiveWorkers = Math.Max(0, state.ActiveWorkers - 1);
            state.TotalGames = Math.Max(state.TotalGames, state.ProcessedGames + state.ActiveWorkers + CountQueuedForUser(steamId));

            if (state.ActiveWorkers == 0 && CountQueuedForUser(steamId) == 0)
            {
                state.IsRunning = false;
                state.FinishedAt = DateTime.Now;
            }
        }

        private int CountQueuedForUser(string? steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
                return _queueService.Size;

            return _queueService.CountWhere(item => string.Equals(item.UserId, steamId, StringComparison.Ordinal));
        }

        private AchievementsSyncProgress ToProgress(TrackerState state, int queueSize)
        {
            return new AchievementsSyncProgress
            {
                SteamId = state.SteamId,
                IsRunning = state.IsRunning || state.ActiveWorkers > 0 || queueSize > 0,
                TotalGames = state.TotalGames,
                ProcessedGames = state.ProcessedGames,
                QueueSize = queueSize,
                LastGameName = state.LastGameName,
                StartedAt = state.StartedAt,
                FinishedAt = state.FinishedAt
            };
        }

        private static void Merge(TrackerState target, TrackerState source)
        {
            target.ActiveWorkers += source.ActiveWorkers;
            target.ProcessedGames += source.ProcessedGames;
            target.TotalGames += source.TotalGames;
            target.IsRunning |= source.IsRunning;
            target.LastGameName = source.LastGameName ?? target.LastGameName;
            target.StartedAt = Earlier(target.StartedAt, source.StartedAt);
            target.FinishedAt = Later(target.FinishedAt, source.FinishedAt);
            target.SteamId = null;
        }

        private static DateTime? Earlier(DateTime? first, DateTime? second)
        {
            if (first is null)
                return second;
            if (second is null)
                return first;
            return first <= second ? first : second;
        }

        private static DateTime? Later(DateTime? first, DateTime? second)
        {
            if (first is null)
                return second;
            if (second is null)
                return first;
            return first >= second ? first : second;
        }

        private sealed class TrackerState
        {
            public string? SteamId { get; set; }

            public int ActiveWorkers { get; set; }

            public int ProcessedGames { get; set; }

            public int TotalGames { get; set; }

            public bool IsRunning { get; set; }

            public string? LastGameName { get; set; }

            public DateTime? StartedAt { get; set; }

            public DateTime? FinishedAt { get; set; }
        }
    }
}
