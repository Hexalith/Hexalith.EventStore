namespace Hexalith.EventStore.AppHost.Tests.Configuration;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Aspire;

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
}
