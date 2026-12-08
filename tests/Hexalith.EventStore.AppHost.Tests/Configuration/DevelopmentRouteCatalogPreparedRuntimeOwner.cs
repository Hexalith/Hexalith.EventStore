using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Retains one prepared runtime-snapshot owner and its Aspire host across drift assertions.</summary>
internal sealed class DevelopmentRouteCatalogPreparedRuntimeOwner : IAsyncDisposable
{
    public DevelopmentRouteCatalogPreparedRuntimeOwner(
        string root,
        string output,
        string projectPath,
        IDistributedApplicationBuilder builder,
        IResourceBuilder<ProjectResource> selected,
        DistributedApplication application,
        DevelopmentRouteCatalogPreparedOwner prepared,
        string targetPath,
        string? isolatedRuntime = null)
    {
        Root = root;
        Output = output;
        ProjectPath = projectPath;
        Builder = builder;
        Selected = selected;
        Application = application;
        Prepared = prepared;
        TargetPath = targetPath;
        IsolatedRuntime = isolatedRuntime;
    }

    public string Root { get; }

    public string Output { get; }

    public string ProjectPath { get; }

    public IDistributedApplicationBuilder Builder { get; }

    public IResourceBuilder<ProjectResource> Selected { get; }

    public DistributedApplication Application { get; }

    public DevelopmentRouteCatalogPreparedOwner Prepared { get; }

    public string TargetPath { get; }

    public string? IsolatedRuntime { get; }

    public async ValueTask DisposeAsync()
    {
        Application.Dispose();
        await Prepared.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
