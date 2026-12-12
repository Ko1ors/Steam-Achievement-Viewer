namespace Sav.Common.Models.DTOs
{
    public class CurrentUserDto
    {
        public string? AppMode { get; set; }

        public bool IsLoggedIn { get; set; }

        public string? SteamId { get; set; }

        public UserProfileDto? Profile { get; set; }

        public int QueueSize { get; set; }
    }
}
