namespace Sav.Common.Services
{
    public interface IGameCoverService
    {
        /// <summary>
        /// Returns the store artwork URL for the given app, or <c>null</c> when Steam has no
        /// store page for it (DLC, test branches, delisted apps).
        /// </summary>
        Task<string?> GetCoverUrlAsync(string? appId);
    }
}
