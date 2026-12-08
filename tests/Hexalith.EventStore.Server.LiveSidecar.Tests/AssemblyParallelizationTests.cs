using System.Reflection;

using Shouldly;

using Xunit.Sdk;
using Xunit.v3;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests;

/// <summary>
/// Tests assembly-level xUnit parallelization metadata.
/// </summary>
public sealed class AssemblyParallelizationTests
{
    /// <summary>
    /// Verifies live-sidecar tests parallelize independent collections while honoring non-parallel collections.
    /// </summary>
    [Fact]
    public void AssemblyEnablesCollectionParallelization()
    {
        ParallelizationAttribute attribute = typeof(AssemblyParallelizationTests).Assembly
            .GetCustomAttribute<ParallelizationAttribute>()
            .ShouldNotBeNull();

        attribute.GetMode().ShouldBe(ParallelMode.Collections);
    }
}
