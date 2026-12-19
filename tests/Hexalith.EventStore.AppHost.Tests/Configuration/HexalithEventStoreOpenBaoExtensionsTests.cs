using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.Aspire;

using Microsoft.Extensions.Configuration;

using Shouldly;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Testing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>
/// Verifies local non-production OpenBao Aspire composition, pinned OCI digest, secret parameter /
/// protected temporary token file, HTTP health check, WaitFor ordering, component scoping, and opt-out (Story 7.6).
/// </summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class HexalithEventStoreOpenBaoExtensionsTests
{
    [Fact]
    public void AddHexalithEventStoreOpenBao_DefaultRunMode_ProvisionsPinnedNonProductionContainerWithHealthCheckAndProtectedTokenFile()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();

        using HexalithEventStoreOpenBaoResources? resources = builder.AddHexalithEventStoreOpenBao();

        _ = resources.ShouldNotBeNull();
        resources.ModeLabel.ShouldBe(HexalithEventStoreOpenBaoOptions.NonProductionModeLabel);
        resources.OpenBao.Resource.Name.ShouldBe(HexalithEventStoreOpenBaoOptions.DefaultResourceName);
        resources.DevRootToken.Resource.Secret.ShouldBeTrue();

        ContainerImageAnnotation image = resources.OpenBao.Resource.Annotations
            .OfType<ContainerImageAnnotation>()
            .Single();
        image.Registry.ShouldBe("quay.io");
        image.Image.ShouldBe("openbao/openbao");
        image.Tag.ShouldBeNull();
        image.SHA256.ShouldBe(HexalithEventStoreOpenBaoOptions.DefaultImageSha256);

        resources.OpenBao.Resource.Annotations
            .OfType<HealthCheckAnnotation>()
            .ShouldNotBeEmpty();

        File.Exists(resources.TokenFilePath).ShouldBeTrue();
        string tokenText = File.ReadAllText(resources.TokenFilePath);
        tokenText.ShouldStartWith("hexalith-dev-");
        tokenText.Length.ShouldBeGreaterThanOrEqualTo(32);

        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode mode = File.GetUnixFileMode(resources.TokenFilePath);
            mode.ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        string tokenFilePath = resources.TokenFilePath;
        resources.Dispose();
        File.Exists(tokenFilePath).ShouldBeFalse();
    }

    [Fact]
    public void AddHexalithEventStoreOpenBao_WhenDisabledViaConfiguration_ReturnsNull()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EnableOpenBao"] = "false",
        });

        HexalithEventStoreOpenBaoResources? resources = builder.AddHexalithEventStoreOpenBao();

        resources.ShouldBeNull();
        builder.Resources.ShouldNotContain(r => r.Name == HexalithEventStoreOpenBaoOptions.DefaultResourceName);
    }

    [Fact]
    public void AddHexalithEventStoreOpenBao_InPublishMode_ReturnsNull()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(["--AppHost:Operation=publish"]);

        HexalithEventStoreOpenBaoResources? resources = builder.AddHexalithEventStoreOpenBao();

        resources.ShouldBeNull();
        builder.Resources.ShouldNotContain(r => r.Name == HexalithEventStoreOpenBaoOptions.DefaultResourceName);
    }

    [Fact]
    public async Task AppHostRunMode_DefaultOpenBao_ScopesOnlyToEventStoreAndWaitsBeforeSidecarStart()
    {
        string? priorSkip = Environment.GetEnvironmentVariable("SKIP_PREREQUISITE_CHECK");
        string? priorKeycloak = Environment.GetEnvironmentVariable("EnableKeycloak");
        string? priorOpenBao = Environment.GetEnvironmentVariable("EnableOpenBao");
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("EnableOpenBao", null);

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>()
                .ConfigureAwait(true);

            ContainerResource openBaoContainer = builder.Resources.OfType<ContainerResource>()
                .Single(static c => c.Name == HexalithEventStoreOpenBaoOptions.DefaultResourceName);
            ContainerImageAnnotation image = openBaoContainer.Annotations.OfType<ContainerImageAnnotation>().Single();
            image.Registry.ShouldBe("quay.io");
            image.Image.ShouldBe("openbao/openbao");
            image.Tag.ShouldBeNull();
            image.SHA256.ShouldBe(HexalithEventStoreOpenBaoOptions.DefaultImageSha256);

            DaprComponentResource openBaoComponent = builder.Resources.OfType<DaprComponentResource>()
                .Single(static c => c.Name == "openbao");
            string stagedYamlPath = openBaoComponent.Options.ShouldNotBeNull().LocalPath.ShouldNotBeNull();
            File.Exists(stagedYamlPath).ShouldBeTrue();
            string stagedYaml = File.ReadAllText(stagedYamlPath);
            stagedYaml.ShouldContain("vaultTokenMountPath");
            stagedYaml.ShouldNotContain("hexalith-dev-");
            stagedYaml.ShouldNotContain("name: vaultToken\n");

            ProjectResource eventStore = builder.Resources.OfType<ProjectResource>()
                .Single(static p => p.Name == "eventstore");
            eventStore.Annotations.OfType<WaitAnnotation>()
                .ShouldContain(w => w.Resource == openBaoContainer);

            eventStore.TryGetLastAnnotation(out DaprSidecarAnnotation? eventStoreSidecar).ShouldBeTrue();
            eventStoreSidecar!.Sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>()
                .ShouldContain(r => r.Component.Name == "openbao");
            eventStoreSidecar.Sidecar.Annotations.OfType<WaitAnnotation>()
                .ShouldContain(w => w.Resource == openBaoContainer);

            // Zero-infra sidecars must never receive openbao.
            foreach (string zeroInfraApp in new[] { "eventstore-admin-ui", "sample", "sample-api", "sample-blazor-ui", "tenants-api" })
            {
                ProjectResource resource = builder.Resources.OfType<ProjectResource>().Single(p => p.Name == zeroInfraApp);
                resource.TryGetLastAnnotation(out DaprSidecarAnnotation? sidecar).ShouldBeTrue();
                sidecar!.Sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>()
                    .ShouldNotContain(r => r.Component.Name == "openbao");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", priorSkip);
            Environment.SetEnvironmentVariable("EnableKeycloak", priorKeycloak);
            Environment.SetEnvironmentVariable("EnableOpenBao", priorOpenBao);
        }
    }

    [Fact]
    public async Task AppHostRunMode_WithEnableOpenBaoFalse_OmitsOpenBaoResources()
    {
        string? priorSkip = Environment.GetEnvironmentVariable("SKIP_PREREQUISITE_CHECK");
        string? priorKeycloak = Environment.GetEnvironmentVariable("EnableKeycloak");
        string? priorOpenBao = Environment.GetEnvironmentVariable("EnableOpenBao");
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("EnableOpenBao", "false");

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>()
                .ConfigureAwait(true);

            builder.Resources.OfType<ContainerResource>().ShouldNotContain(static c => c.Name == HexalithEventStoreOpenBaoOptions.DefaultResourceName);
            builder.Resources.OfType<DaprComponentResource>().ShouldNotContain(static c => c.Name == "openbao");
        }
        finally
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", priorSkip);
            Environment.SetEnvironmentVariable("EnableKeycloak", priorKeycloak);
            Environment.SetEnvironmentVariable("EnableOpenBao", priorOpenBao);
        }
    }
}
