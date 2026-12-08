namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Provides one reusable workspace for selected-owner build preparation tests so restore artifacts are reused.</summary>
public sealed class DevelopmentRouteCatalogOwnerPreparationFixture : IDisposable
{
    public DevelopmentRouteCatalogOwnerPreparationFixture()
    {
        Root = Directory.CreateTempSubdirectory("catalog-selected-project-shared-").FullName;
        Output = Path.Combine(Root, "selected-output") + Path.DirectorySeparatorChar;
    }

    internal string Root { get; }

    internal string Output { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
