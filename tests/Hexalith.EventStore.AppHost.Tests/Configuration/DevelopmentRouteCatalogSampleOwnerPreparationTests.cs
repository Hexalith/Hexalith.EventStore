using System.Reflection;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Prepares the optional native Sample owner project in parallel with synthetic preparation tests.</summary>
public sealed class DevelopmentRouteCatalogSampleOwnerPreparationTests
{
    /// <summary>The optional native Sample is prepared from its selected project, preserving all seven actual owner operations.</summary>
    [Fact(Timeout = 120000)]
    public async Task ActualSelectedSampleLoadsItsCompleteExistingOwnerInventoryAsync()
    {
        DirectoryInfo? root = new(Path.GetDirectoryName(new EventStoreProjectMetadata().ProjectPath)!);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Hexalith.EventStore.slnx")))
        {
            root = root.Parent;
        }

        string path = Path.Combine(
            root?.FullName ?? throw new DirectoryNotFoundException("The selected SDK Sample root is required."),
            "samples",
            "Hexalith.EventStore.Sample",
            "Hexalith.EventStore.Sample.csproj");
        string configuration = typeof(RouteCatalogEnvelope).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
        builder.Environment.EnvironmentName = "Development";
        var selected = builder.AddProject("optional-selected-sample", path);
#pragma warning disable ASPIREEXTENSION001
        var launch = (ProjectLaunchConfiguration)await selected.Resource.CreateLaunchConfigurationAsync(
            ExecutableLaunchMode.NoDebug,
            TestContext.Current.CancellationToken);
        launch.BuildConfiguration = configuration;
        selected.WithDebugSupport(_ => Task.FromResult(launch), "project");
#pragma warning restore ASPIREEXTENSION001
        await using var prepared = await selected.PrepareEventStoreDevelopmentOwnerAsync(
            TimeSpan.FromSeconds(90),
            TestContext.Current.CancellationToken);
        var operations = CompiledRouteCatalogDeclarations.ReadOperations([prepared.Owner.Contracts]);
        operations.Count.ShouldBe(7);
        operations.Count(operation => operation.Ingress == "public" && operation.Eligibility == "UI-only").ShouldBe(6);
        operations.Count(operation => operation.Ingress == "internal").ShouldBe(1);
        prepared.Owner.Contracts.GetName().Name.ShouldBe("Hexalith.EventStore.Sample");
        prepared.Owner.Project.ShouldBeSameAs(selected);
    }
}
