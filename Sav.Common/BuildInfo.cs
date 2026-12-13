using System.Reflection;
using System.Text.RegularExpressions;

namespace Sav.Common
{
    /// <summary>
    /// Build identity of the running assembly: informational version plus the exact
    /// git commit it was built from, so a deployed instance can be traced to a commit.
    /// </summary>
    public static class BuildInfo
    {
        public static string Version { get; } = GetInformationalVersion();

        public static string Commit { get; } = GetCommit();

        public static string ShortCommit => Commit.Length > 7 ? Commit[..7] : Commit;

        public static string Display =>
            string.IsNullOrEmpty(Commit) ? Version : $"{VersionWithoutSuffix}+{ShortCommit}";

        private static string VersionWithoutSuffix => Version.Split('+', 2)[0];

        public static string CommitUrl(string repositoryUrl) =>
            string.IsNullOrEmpty(Commit) || string.IsNullOrWhiteSpace(repositoryUrl)
                ? string.Empty
                : $"{repositoryUrl.TrimEnd('/')}/commit/{Commit}";

        private static string GetInformationalVersion() =>
            typeof(BuildInfo).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? string.Empty;

        private static string GetCommit()
        {
            // Exact source revision stamped by the SDK (SourceLink). CI sets SourceRevisionId
            // explicitly because actions/checkout is shallow by default.
            var revision = typeof(BuildInfo).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "SourceRevisionId")?.Value;
            if (!string.IsNullOrWhiteSpace(revision))
                return revision.Trim();

            // Fallback: the "+<sha>" semver build-metadata suffix of the informational version
            // (present in local builds; "+unknown" in shallow CI checkouts without SourceRevisionId).
            var suffix = Version.Split('+', 2);
            if (suffix.Length == 2 && Regex.IsMatch(suffix[1], "^[0-9a-fA-F]{7,40}$"))
                return suffix[1];

            return string.Empty;
        }
    }
}
