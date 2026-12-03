using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Eventing;
using global::Aspire.Hosting.Lifecycle;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.Aspire;

using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Exercises the same catalog model and toolkit renderer without claiming live container qualification.</summary>
public sealed class DevelopmentContainerRouteCatalogModelTests
{
    /// <summary>Only the selected cohort gets catalog mounts, signed activation settings and the actual rendered authority bytes.</summary>
    [Fact]
    public async Task PrivateContainerPathsMatchTheRenderedSidecarInputs()
    {
        if (!OperatingSystem.IsLinux()) return;
        string directory = Directory.CreateTempSubdirectory("container-catalog-model-").FullName;
        try
        {
            string acl = Path.Combine(directory, "config.json");
            string state = Path.Combine(directory, "state.json");
            await File.WriteAllTextAsync(acl, """{"kind":"Configuration","spec":{"accessControl":{"defaultAction":"deny","trustDomain":"public"}}}""", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(state, """{"kind":"Component","spec":{"type":"state.redis","metadata":[{"name":"redisHost","value":"127.0.0.1:16379"}]}}""", TestContext.Current.CancellationToken);
            var app = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            app.Configuration["DcpPublisher:CliPath"] = Path.Combine(directory, "model-only-dcp");
            app.Configuration["DcpPublisher:DashboardPath"] = Path.Combine(directory, "model-only-dashboard");
            app.Environment.EnvironmentName = "Development";
            app.AddDapr(options => options.DaprPath = Path.Combine(directory, "model-only-dapr"));
            IResourceBuilder<ContainerResource> Add(string name, bool pinned = true) => app
                .AddContainer(name, "registry.example.com/image" + (pinned ? "@sha256:" + new string('a', 64) : ":latest"))
                .WithHttpEndpoint(targetPort: 8080, name: "http")
                .WithDaprSidecar(sidecar => sidecar.WithOptions(new DaprSidecarOptions { AppId = name, Config = acl }));
            var gateway = Add("gateway");
            var domain = Add("domain");
            var caller = Add("caller", pinned: false);
            var owners = new DevelopmentRouteCatalogOwner<ContainerResource>[]
            {
                new(domain, typeof(DevelopmentCatalogProbeDeclarations).Assembly, typeof(DevelopmentCatalogProbeDeclarations).Assembly),
            };
            var options = DevelopmentCatalogModelCustody.Create(directory);
            Should.Throw<InvalidOperationException>(() => app.AddEventStoreDevelopmentContainerRouteCatalog(gateway, owners,
                [new(gateway, []), new(domain, []), new(caller, [])], state, options)).Message.ShouldContain("digest-pinned");

            var catalog = app.AddEventStoreDevelopmentContainerRouteCatalog(gateway, owners,
                [new(gateway, []), new(domain, [new(gateway, "process", ["POST"])])], state, options);
            await using var application = app.Build();
            var model = application.Services.GetRequiredService<DistributedApplicationModel>();
            var eventing = application.Services.GetRequiredService<IDistributedApplicationEventing>();
            foreach (var subscriber in application.Services.GetServices<IDistributedApplicationEventingSubscriber>().Where(subscriber =>
                         subscriber.GetType().Name == "DaprDistributedApplicationLifecycleHook" || subscriber is DevelopmentRouteCatalogComponentObserver))
                await subscriber.SubscribeAsync(eventing, app.ExecutionContext, TestContext.Current.CancellationToken);
            await eventing.PublishAsync(new BeforeStartEvent(application.Services, model), TestContext.Current.CancellationToken);

            var mounts = domain.Resource.Annotations.OfType<ContainerMountAnnotation>().ToArray();
            var coordination = mounts.Single(mount => mount.Target == "/run/hexalith/catalog");
            coordination.IsReadOnly.ShouldBeFalse();
            coordination.Source.ShouldBe(catalog.Directory);
            File.Exists(Path.Combine(coordination.Source!, "catalog.json")).ShouldBeTrue();
            var inputs = mounts.Single(mount => mount.Target == "/run/hexalith/inputs");
            inputs.IsReadOnly.ShouldBeTrue();
            caller.Resource.Annotations.OfType<ContainerMountAnnotation>().ShouldBeEmpty();
            gateway.Resource.Annotations.OfType<ContainerMountAnnotation>()
                .Single(mount => mount.Target.StartsWith("/run/hexalith/owners/", StringComparison.Ordinal)).IsReadOnly.ShouldBeTrue();
            var observer = application.Services.GetServices<IDistributedApplicationEventingSubscriber>()
                .OfType<DevelopmentRouteCatalogComponentObserver>().Single();
            File.ReadAllBytes(Path.Combine(inputs.Source!, "authority.runtime.json")).ShouldBe(File.ReadAllBytes(observer.ComponentPath!));
            var actualAcl = domain.Resource.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar.Annotations
                .OfType<DaprSidecarOptionsAnnotation>().Single().Options.Config;
            actualAcl.ShouldBe(Path.Combine(inputs.Source!, "domain.configuration.json"));
            // No activation is attempted in this model test. Remove the deliberately incomplete run before disposal.
            Directory.Delete(catalog.Directory, recursive: true);
            await catalog.DisposeAsync();
            Directory.Delete(Path.GetDirectoryName(catalog.Directory)!, recursive: true);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
