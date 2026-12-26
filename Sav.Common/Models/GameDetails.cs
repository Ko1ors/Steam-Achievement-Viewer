namespace Sav.Common.Models
{
    public record GameDetails(string AppID, string Name, string? Logo, double? HoursPlayed,
        DateTime? LastPlayedAt, int EarnedCount, int TotalCount);
}
