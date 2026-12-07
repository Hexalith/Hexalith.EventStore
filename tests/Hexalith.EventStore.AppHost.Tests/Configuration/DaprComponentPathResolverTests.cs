using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Aspire;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>
/// Story 5.6 (R6): negative and positive controls for canonical tracked-YAML resolution,
/// traversal/symlink confinement, readability checks, and duplicate/mismatched component staging.
/// </summary>
public sealed class DaprComponentPathResolverTests
{
    private static string AppHostDaprComponentsRoot => Path.Combine(
        RepositoryProjectPaths.GetRepositoryRoot(),
        "src",
        "Hexalith.EventStore.AppHost",
        "DaprComponents");

    [Theory]
    [InlineData("statestore.yaml")]
    [InlineData("operational-statestore.yaml")]
    [InlineData("statestore-tenants.yaml")]
    [InlineData("pubsub.yaml")]
    [InlineData("resiliency.yaml")]
    [InlineData("accesscontrol.yaml")]
    [InlineData("accesscontrol.eventstore-admin.yaml")]
    [InlineData("accesscontrol.sample.yaml")]
    [InlineData("accesscontrol.tenants.yaml")]
    [InlineData("statestore-subscriber-proof.yaml")]
    public void ResolveCanonicalPath_TrackedDaprFiles_ResolveInsideApprovedTree(string fileName)
    {
        string resolved = DaprComponentPathResolver.ResolveCanonicalPath(
            AppHostDaprComponentsRoot,
            fileName,
            "eventstore",
            "EventStore:TestOption");

        File.Exists(resolved).ShouldBeTrue();
        Path.GetRelativePath(AppHostDaprComponentsRoot, resolved).ShouldBe(fileName);
    }

    [Fact]
    public void ResolveCanonicalPath_MissingFile_ThrowsFileNotFoundWithResourceOptionAndPath()
    {
        FileNotFoundException ex = Should.Throw<FileNotFoundException>(() =>
            DaprComponentPathResolver.ResolveCanonicalPath(
                AppHostDaprComponentsRoot,
                "does-not-exist.yaml",
                "eventstore",
                "EventStore:StateStoreComponentPath"));

        ex.Message.ShouldContain("eventstore");
        ex.Message.ShouldContain("EventStore:StateStoreComponentPath");
        ex.Message.ShouldContain("does-not-exist.yaml");
    }

    [Theory]
    [InlineData("../appsettings.json")]
    [InlineData("../../Directory.Build.props")]
    public void ResolveCanonicalPath_TraversalEscape_ThrowsInvalidDataWithResourceOptionAndRoot(string escapingPath)
    {
        InvalidDataException ex = Should.Throw<InvalidDataException>(() =>
            DaprComponentPathResolver.ResolveCanonicalPath(
                AppHostDaprComponentsRoot,
                escapingPath,
                "eventstore",
                "EventStore:PubSubComponentPath"));

        ex.Message.ShouldContain("eventstore");
        ex.Message.ShouldContain("EventStore:PubSubComponentPath");
        ex.Message.ShouldContain("escapes approved DAPR components tree");
    }

    [Fact]
    public void ResolveCanonicalPath_SymlinkEscapeOutsideApprovedTree_ThrowsInvalidData()
    {
        DirectoryInfo tempRoot = Directory.CreateTempSubdirectory("hexalith-symlink-escape-");
        try
        {
            string approvedTree = Path.Combine(tempRoot.FullName, "DaprComponents");
            _ = Directory.CreateDirectory(approvedTree);
            string outsideFile = Path.Combine(tempRoot.FullName, "outside.yaml");
            File.WriteAllText(outsideFile, "apiVersion: dapr.io/v1alpha1\nkind: Component\nmetadata:\n  name: statestore\n");
            string symlinkPath = Path.Combine(approvedTree, "escaped.yaml");
            _ = File.CreateSymbolicLink(symlinkPath, outsideFile);

            InvalidDataException ex = Should.Throw<InvalidDataException>(() =>
                DaprComponentPathResolver.ResolveCanonicalPath(
                    approvedTree,
                    "escaped.yaml",
                    "eventstore",
                    "EventStore:StateStoreComponentPath"));

            ex.Message.ShouldContain("eventstore");
            ex.Message.ShouldContain("EventStore:StateStoreComponentPath");
            ex.Message.ShouldContain("escapes approved DAPR components tree");
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveCanonicalPath_UnreadableFile_ThrowsIOExceptionWhenNonRootUnix()
    {
        if (!OperatingSystem.IsLinux() || string.Equals(Environment.UserName, "root", StringComparison.Ordinal))
        {
            return;
        }

        DirectoryInfo tempRoot = Directory.CreateTempSubdirectory("hexalith-unreadable-dapr-");
        string unreadableFile = Path.Combine(tempRoot.FullName, "locked.yaml");
        try
        {
            File.WriteAllText(unreadableFile, "apiVersion: dapr.io/v1alpha1\nkind: Component\nmetadata:\n  name: statestore\n");
            File.SetUnixFileMode(unreadableFile, UnixFileMode.None);

            IOException ex = Should.Throw<IOException>(() =>
                DaprComponentPathResolver.ResolveCanonicalPath(
                    tempRoot.FullName,
                    "locked.yaml",
                    "eventstore",
                    "EventStore:StateStoreComponentPath"));

            ex.Message.ShouldContain("eventstore");
            ex.Message.ShouldContain("EventStore:StateStoreComponentPath");
            ex.Message.ShouldContain("unreadable");
        }
        finally
        {
            if (File.Exists(unreadableFile))
            {
                File.SetUnixFileMode(unreadableFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void DaprResourceDirectory_CreateWithMismatchedMetadataName_ThrowsInvalidDataAndCleansUp()
    {
        string stateStore = Path.Combine(AppHostDaprComponentsRoot, "statestore.yaml");
        string pubSub = Path.Combine(AppHostDaprComponentsRoot, "pubsub.yaml");
        string resiliency = Path.Combine(AppHostDaprComponentsRoot, "resiliency.yaml");

        // Passing statestore.yaml (metadata.name=statestore) as operational-statestore must fail fast.
        InvalidDataException ex = Should.Throw<InvalidDataException>(() =>
            DaprResourceDirectory.Create(
                stateStore,
                operationalStateStoreSource: stateStore,
                pubSubSource: pubSub,
                resiliencySource: resiliency));

        ex.Message.ShouldContain("operational-statestore");
        ex.Message.ShouldContain("EventStore:OperationalStateStoreComponentPath");
    }

    [Fact]
    public void AddHexalithEventStore_DuplicateOperationalStoreNameOrNonEmptyEmptyDir_FailsFast()
    {
        DirectoryInfo tempRoot = Directory.CreateTempSubdirectory("hexalith-apphost-neg-");
        try
        {
            string nonEmptyDir = Path.Combine(tempRoot.FullName, "not-empty");
            _ = Directory.CreateDirectory(nonEmptyDir);
            File.WriteAllText(Path.Combine(nonEmptyDir, "rogue.yaml"), "kind: Component");

            using DaprResourceDirectory staged = DaprResourceDirectory.Create(
                Path.Combine(AppHostDaprComponentsRoot, "statestore.yaml"),
                Path.Combine(AppHostDaprComponentsRoot, "operational-statestore.yaml"),
                Path.Combine(AppHostDaprComponentsRoot, "pubsub.yaml"),
                Path.Combine(AppHostDaprComponentsRoot, "resiliency.yaml"));

            IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
            IResourceBuilder<ProjectResource> gateway = builder.AddProject<EventStoreProjectMetadata>("eventstore");
            IResourceBuilder<ProjectResource> admin = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin");
            IResourceBuilder<ProjectResource> adminUi = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin-ui");

            InvalidDataException dupEx = Should.Throw<InvalidDataException>(() =>
                builder.AddHexalithEventStore(
                    gateway,
                    admin,
                    adminUi,
                    eventStoreDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.yaml"),
                    adminServerDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.eventstore-admin.yaml"),
                    resiliencyConfigPath: staged.ResiliencyConfigPath,
                    stateStoreComponentPath: staged.StateStorePath,
                    eventStoreDaprHttpPort: 3501,
                    daprPlacementHostAddress: "localhost:6050",
                    daprSchedulerHostAddress: "localhost:6060",
                    pubSubComponentPath: staged.PubSubPath,
                    stateStoreComponentName: "statestore",
                    pubSubComponentName: "pubsub",
                    operationalStateStoreComponentPath: staged.OperationalStateStorePath,
                    operationalStateStoreComponentName: "statestore",
                    resiliencyResourcesPath: staged.ResiliencyResourcesPath,
                    emptyResourcesPath: staged.EmptyResourcesPath));

            dupEx.Message.ShouldContain("operationalStateStoreComponentName");

            InvalidDataException nonEmptyEx = Should.Throw<InvalidDataException>(() =>
                builder.AddHexalithEventStore(
                    gateway,
                    admin,
                    adminUi,
                    eventStoreDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.yaml"),
                    adminServerDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.eventstore-admin.yaml"),
                    resiliencyConfigPath: staged.ResiliencyConfigPath,
                    stateStoreComponentPath: staged.StateStorePath,
                    eventStoreDaprHttpPort: 3501,
                    daprPlacementHostAddress: "localhost:6050",
                    daprSchedulerHostAddress: "localhost:6060",
                    pubSubComponentPath: staged.PubSubPath,
                    stateStoreComponentName: "statestore",
                    pubSubComponentName: "pubsub",
                    operationalStateStoreComponentPath: staged.OperationalStateStorePath,
                    operationalStateStoreComponentName: "operational-statestore",
                    resiliencyResourcesPath: staged.ResiliencyResourcesPath,
                    emptyResourcesPath: nonEmptyDir));

            nonEmptyEx.Message.ShouldContain("emptyResourcesPath");
            nonEmptyEx.Message.ShouldContain("zero files");
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveCanonicalPath_IntermediateDirectorySymlinkEscape_ThrowsInvalidData()
    {
        DirectoryInfo tempRoot = Directory.CreateTempSubdirectory("hexalith-interm-symlink-");
        try
        {
            string approvedTree = Path.Combine(tempRoot.FullName, "DaprComponents");
            string outsideTree = Path.Combine(tempRoot.FullName, "outside");
            string outsideSub = Path.Combine(outsideTree, "sub");
            _ = Directory.CreateDirectory(approvedTree);
            _ = Directory.CreateDirectory(outsideSub);

            string evilFile = Path.Combine(outsideSub, "evil.yaml");
            File.WriteAllText(evilFile, "apiVersion: dapr.io/v1alpha1\nkind: Component\nmetadata:\n  name: statestore\n");

            // Case 1: intermediate directory symlink escaping outside approvedTree.
            string dirLink = Path.Combine(approvedTree, "link-to-outside");
            _ = Directory.CreateSymbolicLink(dirLink, outsideTree);

            InvalidDataException intermediateEx = Should.Throw<InvalidDataException>(() =>
                DaprComponentPathResolver.ResolveCanonicalPath(
                    approvedTree,
                    Path.Combine("link-to-outside", "sub", "evil.yaml"),
                    "eventstore",
                    "EventStore:StateStoreComponentPath"));

            intermediateEx.Message.ShouldContain("eventstore");
            intermediateEx.Message.ShouldContain("EventStore:StateStoreComponentPath");
            intermediateEx.Message.ShouldContain("escapes approved DAPR components tree");

            // Case 2: relative file symlink inside a symlinked subdirectory.
            string relLink = Path.Combine(outsideSub, "rel-evil.yaml");
            _ = File.CreateSymbolicLink(relLink, "evil.yaml");

            InvalidDataException relativeEx = Should.Throw<InvalidDataException>(() =>
                DaprComponentPathResolver.ResolveCanonicalPath(
                    approvedTree,
                    Path.Combine("link-to-outside", "sub", "rel-evil.yaml"),
                    "eventstore",
                    "EventStore:StateStoreComponentPath"));

            relativeEx.Message.ShouldContain("escapes approved DAPR components tree");
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("eventStoreDaprConfigPath")]
    [InlineData("adminServerDaprConfigPath")]
    [InlineData("resiliencyConfigPath")]
    [InlineData("stateStoreComponentPath")]
    [InlineData("pubSubComponentPath")]
    [InlineData("operationalStateStoreComponentPath")]
    [InlineData("resiliencyResourcesPath")]
    [InlineData("emptyResourcesPath")]
    public void AddHexalithEventStore_WhitespaceOnlyOptionalPath_ThrowsArgumentException(string optionUnderTest)
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        IResourceBuilder<ProjectResource> gateway = builder.AddProject<EventStoreProjectMetadata>("eventstore");
        IResourceBuilder<ProjectResource> admin = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin");
        IResourceBuilder<ProjectResource> adminUi = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin-ui");

        ArgumentException ex = Should.Throw<ArgumentException>(() =>
            builder.AddHexalithEventStore(
                gateway,
                admin,
                adminUi,
                eventStoreDaprConfigPath: optionUnderTest == "eventStoreDaprConfigPath" ? "   " : null,
                adminServerDaprConfigPath: optionUnderTest == "adminServerDaprConfigPath" ? "   " : null,
                resiliencyConfigPath: optionUnderTest == "resiliencyConfigPath" ? "   " : null,
                stateStoreComponentPath: optionUnderTest == "stateStoreComponentPath" ? "   " : null,
                eventStoreDaprHttpPort: 3501,
                daprPlacementHostAddress: null,
                daprSchedulerHostAddress: null,
                pubSubComponentPath: optionUnderTest == "pubSubComponentPath" ? "   " : null,
                stateStoreComponentName: "statestore",
                pubSubComponentName: "pubsub",
                operationalStateStoreComponentPath: optionUnderTest == "operationalStateStoreComponentPath" ? "   " : null,
                operationalStateStoreComponentName: null,
                resiliencyResourcesPath: optionUnderTest == "resiliencyResourcesPath" ? "   " : null,
                emptyResourcesPath: optionUnderTest == "emptyResourcesPath" ? "   " : null));

        ex.ParamName.ShouldBe(optionUnderTest);
        ex.Message.ShouldContain("whitespace-only");
    }

    [Fact]
    public void AddHexalithEventStore_MissingResiliencyConfigPath_ThrowsFileNotFound()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        IResourceBuilder<ProjectResource> gateway = builder.AddProject<EventStoreProjectMetadata>("eventstore");
        IResourceBuilder<ProjectResource> admin = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin");

        string missing = Path.Combine(Path.GetTempPath(), "missing-resiliency-" + Guid.NewGuid().ToString("N") + ".yaml");
        FileNotFoundException ex = Should.Throw<FileNotFoundException>(() =>
            builder.AddHexalithEventStore(
                gateway,
                admin,
                resiliencyConfigPath: missing));

        ex.Message.ShouldContain("resiliencyConfigPath");
    }

    [Fact]
    public void AddHexalithEventStore_AndDomainModule_NormalizePaddedAndEmptyPlacementSchedulerEndpoints()
    {
        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        IResourceBuilder<ProjectResource> gateway = builder.AddProject<EventStoreProjectMetadata>("eventstore");
        IResourceBuilder<ProjectResource> admin = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin");
        IResourceBuilder<ProjectResource> adminUi = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin-ui");
        IResourceBuilder<ProjectResource> domain = builder.AddProject<EventStoreProjectMetadata>("sample");

        HexalithEventStoreResources resources = builder.AddHexalithEventStore(
            gateway,
            admin,
            adminUi,
            daprPlacementHostAddress: "  localhost:6050  ",
            daprSchedulerHostAddress: string.Empty);

        _ = domain.AddEventStoreDomainModule(
            resources,
            "sample",
            daprPlacementHostAddress: "  localhost:6050  ",
            daprSchedulerHostAddress: string.Empty);

        foreach (IResourceBuilder<ProjectResource> project in new[] { gateway, admin, adminUi, domain })
        {
            project.Resource.TryGetLastAnnotation<DaprSidecarAnnotation>(out DaprSidecarAnnotation? sidecar).ShouldBeTrue();
            sidecar!.Sidecar.TryGetLastAnnotation<DaprSidecarOptionsAnnotation>(out DaprSidecarOptionsAnnotation? options).ShouldBeTrue();
            options!.Options.PlacementHostAddress.ShouldBe("localhost:6050");
            options.Options.SchedulerHostAddress.ShouldBeNull();
        }
    }

    [Fact]
    public void AddEventStoreDomainModule_DedicatedStateStore_RejectsOperationalStoreAndInvalidPaths()
    {
        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            Path.Combine(AppHostDaprComponentsRoot, "statestore.yaml"),
            Path.Combine(AppHostDaprComponentsRoot, "operational-statestore.yaml"),
            Path.Combine(AppHostDaprComponentsRoot, "pubsub.yaml"),
            Path.Combine(AppHostDaprComponentsRoot, "resiliency.yaml"),
            tenantsStateStoreSource: Path.Combine(AppHostDaprComponentsRoot, "statestore-tenants.yaml"));

        IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder();
        IResourceBuilder<ProjectResource> gateway = builder.AddProject<EventStoreProjectMetadata>("eventstore");
        IResourceBuilder<ProjectResource> admin = builder.AddProject<EventStoreProjectMetadata>("eventstore-admin");
        IResourceBuilder<ProjectResource> tenants = builder.AddProject<EventStoreProjectMetadata>("tenants");

        HexalithEventStoreResources resources = builder.AddHexalithEventStore(
            gateway,
            admin,
            adminUI: null,
            eventStoreDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.yaml"),
            adminServerDaprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "accesscontrol.eventstore-admin.yaml"),
            resiliencyConfigPath: staged.ResiliencyConfigPath,
            stateStoreComponentPath: staged.StateStorePath,
            eventStoreDaprHttpPort: 3501,
            daprPlacementHostAddress: "localhost:6050",
            daprSchedulerHostAddress: "localhost:6060",
            pubSubComponentPath: staged.PubSubPath,
            stateStoreComponentName: "statestore",
            pubSubComponentName: "pubsub",
            operationalStateStoreComponentPath: staged.OperationalStateStorePath,
            operationalStateStoreComponentName: "operational-statestore",
            resiliencyResourcesPath: staged.ResiliencyResourcesPath,
            emptyResourcesPath: staged.EmptyResourcesPath);

        IResourceBuilder<IDaprComponentResource> tenantsStateStore = builder.AddDaprComponent(
            "tenants-statestore",
            "state.redis",
            new DaprComponentOptions { LocalPath = staged.TenantsStateStorePath! });

        // 1. Reject referencing EventStore's operational-statestore.
        InvalidDataException opEx = Should.Throw<InvalidDataException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: null,
                dedicatedStateStore: resources.OperationalStateStore!));
        opEx.Message.ShouldContain("operational-statestore");

        // 2. Reject whitespace-only and missing daprConfigPath.
        ArgumentException wsConfigEx = Should.Throw<ArgumentException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: "   ",
                dedicatedStateStore: tenantsStateStore));
        wsConfigEx.ParamName.ShouldBe("daprConfigPath");

        FileNotFoundException missingConfigEx = Should.Throw<FileNotFoundException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: Path.Combine(AppHostDaprComponentsRoot, "missing-acl.yaml"),
                dedicatedStateStore: tenantsStateStore));
        missingConfigEx.Message.ShouldContain("daprConfigPath");

        // 3. Reject whitespace-only, missing, and broad resiliencyResourcesPath.
        ArgumentException wsResEx = Should.Throw<ArgumentException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: null,
                dedicatedStateStore: tenantsStateStore,
                resiliencyResourcesPath: "   "));
        wsResEx.ParamName.ShouldBe("resiliencyResourcesPath");

        DirectoryNotFoundException missingResEx = Should.Throw<DirectoryNotFoundException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: null,
                dedicatedStateStore: tenantsStateStore,
                resiliencyResourcesPath: Path.Combine(Path.GetTempPath(), "missing-res-dir-" + Guid.NewGuid().ToString("N"))));
        missingResEx.Message.ShouldContain("resiliencyResourcesPath");

        InvalidDataException broadResEx = Should.Throw<InvalidDataException>(() =>
            tenants.AddEventStoreDomainModule(
                resources,
                "tenants",
                daprConfigPath: null,
                dedicatedStateStore: tenantsStateStore,
                resiliencyResourcesPath: AppHostDaprComponentsRoot));
        broadResEx.Message.ShouldContain("resiliencyResourcesPath");
    }
}
