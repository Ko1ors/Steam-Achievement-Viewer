using Microsoft.Extensions.Configuration;
using Sav.Common;

namespace Sav.WebApp.Services
{
    public interface IVersionService
    {
        string Version { get; }
        string Commit { get; }
        string ShortCommit { get; }
        string Display { get; }
        string CommitUrl { get; }
    }

    public sealed class VersionService(IConfiguration configuration) : IVersionService
    {
        public string Version => BuildInfo.Version;

        public string Commit => BuildInfo.Commit;

        public string ShortCommit => BuildInfo.ShortCommit;

        public string Display => BuildInfo.Display;

        public string CommitUrl => BuildInfo.CommitUrl(configuration["RepositoryUrl"] ?? string.Empty);
    }
}
