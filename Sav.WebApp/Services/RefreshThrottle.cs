using System.Collections.Concurrent;

namespace Sav.WebApp.Services
{
    /// <summary>
    /// Decides when a web visitor's Steam library may be refreshed again. State lives in memory:
    /// reading a profile must not write to the database, and after a restart each visitor is
    /// refreshed once on their next visit.
    /// </summary>
    public sealed class RefreshThrottle
    {
        private readonly ConcurrentDictionary<string, DateTime> _lastAttempts =
            new(StringComparer.Ordinal);

        private readonly TimeSpan _interval;

        private readonly TimeSpan _retryDelay;

        public RefreshThrottle(TimeSpan interval, TimeSpan retryDelay)
        {
            _interval = interval;
            _retryDelay = retryDelay;
        }

        /// <summary>
        /// Takes the claim for a refresh when the last attempt is older than the interval, so two
        /// simultaneous visits do not both start one.
        /// </summary>
        public bool TryClaim(string steamId, DateTime now)
        {
            while (true)
            {
                if (!_lastAttempts.TryGetValue(steamId, out var last))
                {
                    if (_lastAttempts.TryAdd(steamId, now))
                        return true;

                    continue;
                }

                if (now - last < _interval)
                    return false;

                if (_lastAttempts.TryUpdate(steamId, now, last))
                    return true;
            }
        }

        /// <summary>Records a successful refresh so visits inside the interval stay read-only.</summary>
        public void MarkRefreshed(string steamId, DateTime now) => _lastAttempts[steamId] = now;

        /// <summary>
        /// Makes a transient failure eligible again after the retry delay instead of the full
        /// interval. Permanent failures do not call this, so visits do not keep hitting Steam.
        /// </summary>
        public void ReleaseAfterFailure(string steamId, DateTime now) =>
            _lastAttempts[steamId] = now - _interval + _retryDelay;
    }
}
