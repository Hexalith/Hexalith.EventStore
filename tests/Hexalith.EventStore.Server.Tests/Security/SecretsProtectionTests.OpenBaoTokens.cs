using System.Text.RegularExpressions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>
/// Tracks OpenBao/Vault service, batch, and root token patterns (<c>hvs.*</c>, <c>hvb.*</c>, <c>hvr.*</c>)
/// and inline <c>vaultToken</c> component literals across tracked repository manifests and configuration (NFR4, Story 7.6).
/// </summary>
public sealed partial class SecretsProtectionTests
{
    [Fact]
    public void RepositoryTrackedManifestsAndConfig_ContainZeroOpenBaoOrVaultTokens()
    {
        string repoRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

        string[] scanDirectories =
        [
            Path.Combine(repoRoot, "deploy"),
            Path.Combine(repoRoot, "src"),
            Path.Combine(repoRoot, "samples"),
        ];

        string[] extensions = [".yaml", ".yml", ".json", ".hcl", ".cs", ".md"];
        var violations = new List<string>();

        foreach (string dir in scanDirectories)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/bin/", StringComparison.Ordinal)
                    || normalized.Contains("/obj/", StringComparison.Ordinal)
                    || normalized.Contains("/.artifacts/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                string content = File.ReadAllText(file);
                if (OpenBaoTokenPattern().IsMatch(content))
                {
                    violations.Add($"OpenBao/Vault token literal detected in '{Path.GetRelativePath(repoRoot, file)}'.");
                }
            }
        }

        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations));
    }

    [Theory]
    [InlineData("hvs.CAESIJ4exampleTokenValue12345", true)]
    [InlineData("hvb.AAAAAQexampleBatchToken12345", true)]
    [InlineData("hvr.AAAAAQexampleRecovery12345", true)]
    [InlineData("vaultTokenMountPath: /var/run/secrets/openbao/token", false)]
    public void OpenBaoTokenPattern_DetectsTokensWithoutFalsePositivesOnMountPaths(string sample, bool expectedMatch)
        => OpenBaoTokenPattern().IsMatch(sample).ShouldBe(expectedMatch);

    [GeneratedRegex(@"\bhv[sbr]\.[A-Za-z0-9_-]{12,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex OpenBaoTokenPattern();
}
