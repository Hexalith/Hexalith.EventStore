namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>
/// Isolated parallel class for the repository-wide tracked-file secret scan so it executes
/// concurrently with the 300+ pattern and grammar unit tests in <see cref="SecretsProtectionTests"/>.
/// </summary>
public sealed class TrackedReusableContentSecretsProtectionTests
{
    /// <summary>
    /// Verifies Git-tracked text, including root/build configuration and workflows. Generated output,
    /// VCS data, and submodule contents are excluded by Git's tracked-file model rather than by path.
    /// </summary>
    [Fact]
    public void TrackedReusableContent_DoesNotContainUsableSecrets()
        => SecretsProtectionTests.AssertTrackedReusableContentDoesNotContainUsableSecrets();
}
