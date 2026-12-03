using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Hexalith.EventStore.Aspire;

/// <summary>Exposes only run-private coordination files and read-only compiled owners to the selected containers.</summary>
internal sealed class DevelopmentRouteCatalogContainerFiles
{
    private const string ContainerRun = "/run/hexalith/catalog";
    private const string ContainerInputs = "/run/hexalith/inputs";
    private const string ContainerOwners = "/run/hexalith/owners";
    private readonly string _directory;
    private readonly string _owners;

    internal DevelopmentRouteCatalogContainerFiles(string directory, DevelopmentRouteCatalogCustody custody)
    {
        _directory = Directory.CreateDirectory(Path.Combine(directory, "container-run")).FullName;
        _owners = Directory.CreateDirectory(Path.Combine(directory, "container-owners")).FullName;
        InputsDirectory = Directory.CreateDirectory(Path.Combine(directory, "container-inputs")).FullName;
        if (OperatingSystem.IsLinux())
        {
            foreach (string path in new[] { _directory, _owners, InputsDirectory })
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        PredecessorActivationPath = StagePredecessor("predecessor-activation.json", custody.PredecessorActivationPath);
        PredecessorReadbackPath = StagePredecessor("predecessor-readback.json", custody.PredecessorReadbackPath);
    }

    internal string? PredecessorActivationPath { get; }

    internal string? PredecessorReadbackPath { get; }

    internal string InputsDirectory { get; }

    internal string RenderedComponentPath => Path.Combine(InputsDirectory, "authority.runtime.json");

    internal string HostRunDirectory => _directory;

    internal static bool IsPinned(ContainerResource resource)
    {
        string? digest = resource.Annotations.OfType<ContainerImageAnnotation>().LastOrDefault()?.SHA256;
        return digest is { Length: 64 } && digest.All(char.IsAsciiHexDigitLower);
    }

    internal string Map(string path)
    {
        if (path == _directory) return ContainerRun;
        string? parent = Path.GetDirectoryName(path);
        string root = parent == _directory ? ContainerRun : parent == InputsDirectory ? ContainerInputs
            : throw new InvalidOperationException("The selected file is outside the private container catalog directories.");
        return root + "/" + Path.GetFileName(path);
    }

    internal void Attach(IResourceBuilder<ContainerResource> container)
    {
        container.WithBindMount(_directory, ContainerRun)
            .WithBindMount(InputsDirectory, ContainerInputs, isReadOnly: true);
        container.WithGeneratedEventStoreAppChannelToken();
    }

    internal (string Contracts, string Adapters) StageOwner(IResourceBuilder<ContainerResource> gateway,
        int index, string contracts, string adapters)
    {
        string ownerDirectory = Directory.CreateDirectory(Path.Combine(_owners, index.ToString(System.Globalization.CultureInfo.InvariantCulture))).FullName;
        string containerDirectory = ContainerOwners + "/" + Path.GetFileName(ownerDirectory);
        string contractsDirectory = StageAssemblies(ownerDirectory, "contracts", contracts);
        string adaptersDirectory = Path.GetDirectoryName(contracts) == Path.GetDirectoryName(adapters)
            ? contractsDirectory : StageAssemblies(ownerDirectory, "adapters", adapters);
        gateway.WithBindMount(ownerDirectory, containerDirectory, isReadOnly: true);
        return (containerDirectory + "/" + contractsDirectory + "/" + Path.GetFileName(contracts),
            containerDirectory + "/" + adaptersDirectory + "/" + Path.GetFileName(adapters));
    }

    private static string StageAssemblies(string destination, string name, string selected)
    {
        string target = Directory.CreateDirectory(Path.Combine(destination, name)).FullName;
        string parent = Path.GetDirectoryName(selected) ?? throw new InvalidOperationException("An exact owner assembly is required.");
        foreach (string path in Directory.EnumerateFiles(parent, "*.dll"))
            DevelopmentRouteCatalogCustody.WriteNew(Path.Combine(target, Path.GetFileName(path)), File.ReadAllBytes(path));
        return name;
    }

    private string? StagePredecessor(string name, string? source)
    {
        if (source is null) return null;
        string target = Path.Combine(InputsDirectory, name);
        DevelopmentRouteCatalogCustody.WriteNew(target, File.ReadAllBytes(source));
        return Map(target);
    }
}
