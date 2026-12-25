using System.Globalization;

namespace Sav.Common.Models
{
    public static class PlaytimeHours
    {
        public static bool PlayedInLastTwoWeeks(string? twoWeekHours) =>
            TryParse(twoWeekHours, out var hours) && hours > 0;

        public static bool TwoWeekPlaytimeGrew(string? previousTwoWeeks, string? currentTwoWeeks) =>
            TryParse(previousTwoWeeks, out var previous)
            && TryParse(currentTwoWeeks, out var current)
            && current > previous;

        public static bool TryParse(string? value, out double hours)
        {
            hours = 0;
            return !string.IsNullOrWhiteSpace(value)
                && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out hours);
        }
    }
}
