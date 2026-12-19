using Hexalith.EventStore.Aspire;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost;

/// <summary>Owns the isolated temporary Dapr resource paths for one AppHost instance.</summary>
internal sealed class DaprResourceDirectory : IDisposable
{
    private readonly DirectoryInfo _root;
    private readonly bool _deleteOnDispose;
    private readonly object _gate = new();
    private bool _disposed;

    private DaprResourceDirectory(
        DirectoryInfo root,
        string stateStorePath,
        string? operationalStateStorePath,
        string? pubSubPath,
        string? resiliencyResourcesPath,
        string? resiliencyConfigPath,
        string? tenantsStateStorePath,
        string? subscriberProofStatePath,
        string? openBaoSecretStorePath,
        string emptyResourcesPath,
        bool deleteOnDispose)
    {
        _root = root;
        _deleteOnDispose = deleteOnDispose;
        StateStorePath = stateStorePath;
        OperationalStateStorePath = operationalStateStorePath;
        PubSubPath = pubSubPath;
        ResiliencyResourcesPath = resiliencyResourcesPath;
        ResiliencyConfigPath = resiliencyConfigPath;
        TenantsStateStorePath = tenantsStateStorePath;
        SubscriberProofStatePath = subscriberProofStatePath;
        OpenBaoSecretStorePath = openBaoSecretStorePath;
        EmptyResourcesPath = emptyResourcesPath;
    }

    /// <summary>Gets the actor state-store YAML in an isolated directory that contains no other components.</summary>
    public string StateStorePath { get; }

    /// <summary>Gets the non-actor operational state-store YAML in an isolated directory, if staged.</summary>
    public string? OperationalStateStorePath { get; }

    /// <summary>Gets the tracked pub/sub component YAML in an isolated directory, if staged.</summary>
    public string? PubSubPath { get; }

    /// <summary>Gets the isolated directory containing only <c>resiliency.yaml</c>, if staged.</summary>
    public string? ResiliencyResourcesPath { get; }

    /// <summary>Gets the staged <c>resiliency.yaml</c> file path inside <see cref="ResiliencyResourcesPath"/>, if staged.</summary>
    public string? ResiliencyConfigPath { get; }

    /// <summary>Gets the isolated Tenants state-store YAML path, if staged.</summary>
    public string? TenantsStateStorePath { get; }

    /// <summary>Gets the isolated dev-only subscriber proof state-store YAML path, if staged.</summary>
    public string? SubscriberProofStatePath { get; }

    /// <summary>Gets the isolated non-production OpenBao secret-store YAML path, if staged.</summary>
    public string? OpenBaoSecretStorePath { get; }

    /// <summary>Gets the empty directory for sidecars that receive no components.</summary>
    public string EmptyResourcesPath { get; }

    /// <summary>Creates private Dapr resource paths staging only the state-store component and an empty directory.</summary>
    /// <param name="stateStoreSource">The path of the checked-in state-store component.</param>
    /// <param name="manifestPath">The generated manifest path, if exporting references for later use.</param>
    /// <returns>The directory owner for this AppHost instance.</returns>
    public static DaprResourceDirectory Create(string stateStoreSource, string? manifestPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateStoreSource);

        DirectoryInfo root = CreateRootDirectory(manifestPath);
        try
        {
            HashSet<string> stagedComponentNames = new(StringComparer.Ordinal);
            string stateStorePath = StageComponent(
                root,
                "statestore",
                stateStoreSource,
                expectedComponentName: null,
                resourceName: "eventstore",
                optionName: "EventStore:StateStoreComponentPath",
                stagedComponentNames);
            string emptyResourcesPath = root.CreateSubdirectory("empty").FullName;

            return new DaprResourceDirectory(
                root,
                stateStorePath,
                operationalStateStorePath: null,
                pubSubPath: null,
                resiliencyResourcesPath: null,
                resiliencyConfigPath: null,
                tenantsStateStorePath: null,
                subscriberProofStatePath: null,
                openBaoSecretStorePath: null,
                emptyResourcesPath,
                deleteOnDispose: manifestPath is null);
        }
        catch
        {
            SafeDelete(root);
            throw;
        }
    }

    /// <summary>
    /// Creates isolated per-component, resiliency, and empty staging directories for the full EventStore AppHost topology.
    /// Validates each YAML for readability, kind, expected <c>metadata.name</c>, and uniqueness across staged components.
    /// </summary>
    /// <param name="stateStoreSource">Canonical path to <c>statestore.yaml</c>.</param>
    /// <param name="operationalStateStoreSource">Canonical path to <c>operational-statestore.yaml</c>.</param>
    /// <param name="pubSubSource">Canonical path to <c>pubsub.yaml</c>.</param>
    /// <param name="resiliencySource">Canonical path to <c>resiliency.yaml</c>.</param>
    /// <param name="tenantsStateStoreSource">Optional canonical path to <c>statestore-tenants.yaml</c>.</param>
    /// <param name="subscriberProofStateSource">Optional canonical path to <c>statestore-subscriber-proof.yaml</c>.</param>
    /// <param name="openBaoSecretStoreSource">Optional canonical path to <c>secretstore-openbao.yaml</c>.</param>
    /// <param name="openBaoTokenFilePath">Optional protected temp token file path substituted into the staged OpenBao YAML.</param>
    /// <param name="openBaoHttpPort">Optional local OpenBao HTTP port substituted into the staged OpenBao YAML.</param>
    /// <param name="manifestPath">The generated manifest path, if exporting references for later use.</param>
    /// <returns>The directory owner for this AppHost instance.</returns>
    public static DaprResourceDirectory Create(
        string stateStoreSource,
        string operationalStateStoreSource,
        string pubSubSource,
        string resiliencySource,
        string? tenantsStateStoreSource = null,
        string? subscriberProofStateSource = null,
        string? openBaoSecretStoreSource = null,
        string? openBaoTokenFilePath = null,
        int? openBaoHttpPort = null,
        string? manifestPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateStoreSource);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationalStateStoreSource);
        ArgumentException.ThrowIfNullOrWhiteSpace(pubSubSource);
        ArgumentException.ThrowIfNullOrWhiteSpace(resiliencySource);

        DirectoryInfo root = CreateRootDirectory(manifestPath);
        try
        {
            HashSet<string> stagedComponentNames = new(StringComparer.Ordinal);
            string stateStorePath = StageComponent(
                root,
                "statestore",
                stateStoreSource,
                expectedComponentName: "statestore",
                resourceName: "eventstore",
                optionName: "EventStore:StateStoreComponentPath",
                stagedComponentNames);
            string operationalStateStorePath = StageComponent(
                root,
                "operational-statestore",
                operationalStateStoreSource,
                expectedComponentName: "operational-statestore",
                resourceName: "eventstore",
                optionName: "EventStore:OperationalStateStoreComponentPath",
                stagedComponentNames);
            string pubSubPath = StageComponent(
                root,
                "pubsub",
                pubSubSource,
                expectedComponentName: "pubsub",
                resourceName: "eventstore",
                optionName: "EventStore:PubSubComponentPath",
                stagedComponentNames);
            (string resiliencyResourcesPath, string resiliencyConfigPath) = StageResiliency(
                root,
                resiliencySource,
                resourceName: "eventstore",
                optionName: "EventStore:ResiliencyConfigPath");
            string? tenantsStateStorePath = string.IsNullOrWhiteSpace(tenantsStateStoreSource)
                ? null
                : StageComponent(
                    root,
                    "tenants-statestore",
                    tenantsStateStoreSource,
                    expectedComponentName: "tenants-statestore",
                    resourceName: "tenants",
                    optionName: "Tenants:StateStoreComponentPath",
                    stagedComponentNames);
            string? subscriberProofStatePath = string.IsNullOrWhiteSpace(subscriberProofStateSource)
                ? null
                : StageComponent(
                    root,
                    "subscriber-proof-state",
                    subscriberProofStateSource,
                    expectedComponentName: "subscriber-proof-state",
                    resourceName: "eventstore-test-subscriber",
                    optionName: "TestSubscriber:StateStoreComponentPath",
                    stagedComponentNames);
            string? openBaoSecretStorePath = string.IsNullOrWhiteSpace(openBaoSecretStoreSource)
                ? null
                : StageOpenBaoComponent(
                    root,
                    openBaoSecretStoreSource,
                    openBaoTokenFilePath,
                    openBaoHttpPort,
                    stagedComponentNames);
            string emptyResourcesPath = root.CreateSubdirectory("empty").FullName;

            return new DaprResourceDirectory(
                root,
                stateStorePath,
                operationalStateStorePath,
                pubSubPath,
                resiliencyResourcesPath,
                resiliencyConfigPath,
                tenantsStateStorePath,
                subscriberProofStatePath,
                openBaoSecretStorePath,
                emptyResourcesPath,
                deleteOnDispose: manifestPath is null);
        }
        catch
        {
            SafeDelete(root);
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed || !_deleteOnDispose)
            {
                return;
            }

            _disposed = true;
            SafeDelete(_root);
        }
    }

    private static DirectoryInfo CreateRootDirectory(string? manifestPath)
    {
        const string prefix = "hexalith-eventstore-dapr-";
        return manifestPath is null
            ? Directory.CreateTempSubdirectory(prefix)
            : Directory.CreateDirectory(Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(manifestPath))!,
                prefix + Guid.NewGuid().ToString("N")));
    }

    private static string StageComponent(
        DirectoryInfo root,
        string subdirectoryName,
        string sourcePath,
        string? expectedComponentName,
        string resourceName,
        string optionName,
        HashSet<string> stagedComponentNames)
    {
        byte[] content = ReadValidatedFileBytes(sourcePath, resourceName, optionName);
        string actualName = ValidateYamlDocument(
            content,
            sourcePath,
            expectedKind: "Component",
            expectedName: expectedComponentName,
            resourceName,
            optionName);

        if (!stagedComponentNames.Add(actualName))
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}' ('{sourcePath}'): duplicate DAPR component name '{actualName}' detected across staged resources.");
        }

        string directory = root.CreateSubdirectory(subdirectoryName).FullName;
        string destinationPath = Path.Combine(directory, Path.GetFileName(sourcePath));
        // Copy the bytes without carrying over read-only checkout attributes.
        File.WriteAllBytes(destinationPath, content);
        return destinationPath;
    }

    private static string StageOpenBaoComponent(
        DirectoryInfo root,
        string sourcePath,
        string? tokenFilePath,
        int? httpPort,
        HashSet<string> stagedComponentNames)
    {
        byte[] content = ReadValidatedFileBytes(sourcePath, "eventstore", "EventStore:SecretStoreComponentPath");
        string actualName = ValidateYamlDocument(
            content,
            sourcePath,
            expectedKind: "Component",
            expectedName: "openbao",
            resourceName: "eventstore",
            optionName: "EventStore:SecretStoreComponentPath");

        if (!stagedComponentNames.Add(actualName))
        {
            throw new InvalidDataException(
                $"Resource 'eventstore' option 'EventStore:SecretStoreComponentPath' ('{sourcePath}'): duplicate DAPR component name '{actualName}' detected across staged resources.");
        }

        string text = System.Text.Encoding.UTF8.GetString(content);
        if (!string.IsNullOrWhiteSpace(tokenFilePath))
        {
            string normalizedTokenPath = tokenFilePath.Replace('\\', '/');
            text = text.Replace("{env:OPENBAO_DEV_TOKEN_FILE}", normalizedTokenPath, StringComparison.Ordinal);
        }

        if (httpPort.HasValue && httpPort.Value != HexalithEventStoreOpenBaoOptions.DefaultHttpPort)
        {
            text = text.Replace(
                "http://127.0.0.1:8200",
                $"http://127.0.0.1:{httpPort.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                StringComparison.Ordinal);
        }

        byte[] finalBytes = System.Text.Encoding.UTF8.GetBytes(text);
        _ = ValidateYamlDocument(
            finalBytes,
            sourcePath,
            expectedKind: "Component",
            expectedName: "openbao",
            resourceName: "eventstore",
            optionName: "EventStore:SecretStoreComponentPath");

        string directory = root.CreateSubdirectory("openbao").FullName;
        string destinationPath = Path.Combine(directory, Path.GetFileName(sourcePath));
        File.WriteAllBytes(destinationPath, finalBytes);
        return destinationPath;
    }

    private static (string DirectoryPath, string FilePath) StageResiliency(
        DirectoryInfo root,
        string sourcePath,
        string resourceName,
        string optionName)
    {
        byte[] content = ReadValidatedFileBytes(sourcePath, resourceName, optionName);
        _ = ValidateYamlDocument(
            content,
            sourcePath,
            expectedKind: "Resiliency",
            expectedName: null,
            resourceName,
            optionName);

        string directory = root.CreateSubdirectory("resiliency").FullName;
        string destinationPath = Path.Combine(directory, Path.GetFileName(sourcePath));
        File.WriteAllBytes(destinationPath, content);
        return (directory, destinationPath);
    }

    private static byte[] ReadValidatedFileBytes(string sourcePath, string resourceName, string optionName)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': DAPR YAML not found at '{sourcePath}'.",
                sourcePath);
        }

        try
        {
            return File.ReadAllBytes(sourcePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException(
                $"Resource '{resourceName}' option '{optionName}': DAPR YAML '{sourcePath}' is unreadable ({exception.GetType().Name}).",
                exception);
        }
    }

    private static string ValidateYamlDocument(
        byte[] content,
        string sourcePath,
        string expectedKind,
        string? expectedName,
        string resourceName,
        string optionName)
    {
        try
        {
            YamlStream yaml = new();
            yaml.Load(new StringReader(System.Text.Encoding.UTF8.GetString(content)));
            if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root)
            {
                throw new InvalidDataException($"YAML must contain exactly one root mapping document of kind '{expectedKind}'.");
            }

            if (!root.Children.TryGetValue(new YamlScalarNode("kind"), out YamlNode? kindNode)
                || kindNode is not YamlScalarNode kindScalar
                || !string.Equals(kindScalar.Value, expectedKind, StringComparison.Ordinal))
            {
                string observedKind = (kindNode as YamlScalarNode)?.Value ?? "<missing>";
                throw new InvalidDataException($"kind must be '{expectedKind}' (observed '{observedKind}').");
            }

            if (!root.Children.TryGetValue(new YamlScalarNode("metadata"), out YamlNode? metadataNode)
                || metadataNode is not YamlMappingNode metadata
                || !metadata.Children.TryGetValue(new YamlScalarNode("name"), out YamlNode? nameNode)
                || nameNode is not YamlScalarNode nameScalar
                || string.IsNullOrWhiteSpace(nameScalar.Value))
            {
                throw new InvalidDataException("metadata.name must be a non-empty scalar string.");
            }

            if (expectedName is not null && !string.Equals(nameScalar.Value, expectedName, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"metadata.name must match expected '{expectedName}' (observed '{nameScalar.Value}').");
            }

            return nameScalar.Value;
        }
        catch (Exception exception) when (exception is YamlDotNet.Core.YamlException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}' ('{sourcePath}'): {exception.Message}",
                exception);
        }
    }

    private static void SafeDelete(DirectoryInfo directory)
    {
        try
        {
            directory.Delete(recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
            // The directory has already been removed.
        }
    }
}
