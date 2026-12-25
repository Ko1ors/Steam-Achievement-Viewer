using System.ComponentModel.DataAnnotations.Schema;

namespace Sav.Infrastructure.Entities
{
    [Table("UserGames")]
    public class UserGameEntity : BaseEntity
    {
        public string UserId { get; set; } = null!;

        public string AppID { get; set; } = null!;

        public string? StatsLink { get; set; }

        public string? HoursLast2Weeks { get; set; }

        public string? HoursOnRecord { get; set; }

        public DateTime? LastPlayedAt { get; set; }

        public DateTime? PlayDetectedAt { get; set; }

        public GameSyncStatus SyncStatus { get; set; }

        public DateTime? LastSyncedAt { get; set; }

        public DateTime? LastSyncAttemptedAt { get; set; }

        public string? LastSyncError { get; set; }

        public virtual UserEntity User { get; set; } = null!;

        public virtual GameEntity Game { get; set; } = null!;

        public virtual ICollection<UserAchievementEntity> UserAchievements { get; set; } = new List<UserAchievementEntity>();

        public override object[] GetKeys()
        {
            return new object[] { UserId, AppID };
        }
    }
}
