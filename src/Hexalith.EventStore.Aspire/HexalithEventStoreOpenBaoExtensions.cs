using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

using CommunityToolkit.Aspire.Hosting.Dapr;

namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Provides Aspire hosting extensions for the local non-production OpenBao secret store resource.
/// </summary>
public static class HexalithEventStoreOpenBaoExtensions
{
    private const string FalseLiteral = "false";

    /// <summary>
    /// Adds the pinned official non-production OpenBao container resource to the Aspire distributed application.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="options">Optional OpenBao settings. Defaults pin <c>quay.io/openbao/openbao:2.7.3</c> by OCI digest.</param>
    /// <returns>
    /// The added OpenBao resources, or <see langword="null"/> when <c>EnableOpenBao</c> is set to <c>false</c>
    /// or when executing in publish mode (dev OpenBao is strictly non-production).
    /// </returns>
    public static HexalithEventStoreOpenBaoResources? AddHexalithEventStoreOpenBao(
        this IDistributedApplicationBuilder builder,
        HexalithEventStoreOpenBaoOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        options ??= new HexalithEventStoreOpenBaoOptions();
        ValidateOptions(options);

        if (!builder.ExecutionContext.IsRunMode
            || string.Equals(
                builder.Configuration[options.EnableOpenBaoConfigurationKey]?.Trim(),
                FalseLiteral,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        int effectivePort = ResolveHttpPort(builder.Configuration[options.HttpPortConfigurationKey], options.HttpPort);

        // Generate a fresh per-run high-entropy non-production token (never committed, never persisted).
        string generatedToken = "hexalith-dev-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
        IResourceBuilder<ParameterResource> devRootToken = builder.AddParameter(
            $"{options.ResourceName}-dev-root-token",
            () => generatedToken,
            secret: true);

        (string tempDir, string tokenFilePath) = CreateProtectedTempTokenFile(generatedToken);

        IResourceBuilder<ContainerResource> openBao = builder
            .AddContainer(options.ResourceName, options.ImageName, options.ImageTag)
            .WithImageRegistry(options.ImageRegistry)
            .WithImageSHA256(options.ImageSha256)
            .WithHttpEndpoint(port: effectivePort, targetPort: 8200, name: "http")
            .WithEnvironment("BAO_DEV_ROOT_TOKEN_ID", devRootToken)
            .WithEnvironment("BAO_DEV_LISTEN_ADDRESS", "0.0.0.0:8200")
            .WithEnvironment("HEXALITH_OPENBAO_MODE", HexalithEventStoreOpenBaoOptions.NonProductionModeLabel)
            .WithArgs("server", "-dev")
            .WithHttpHealthCheck("/v1/sys/health", statusCode: 200, endpointName: "http");

        EndpointReference endpoint = openBao.GetEndpoint("http");
        ReferenceExpression address = ReferenceExpression.Create($"{endpoint}");

        return new HexalithEventStoreOpenBaoResources(
            openBao,
            devRootToken,
            address,
            effectivePort,
            tokenFilePath,
            tempDir);
    }

    /// <summary>
    /// Wires a DAPR-enabled project resource to wait for the local OpenBao container and attach the scoped
    /// <c>openbao</c> DAPR secret-store component to its sidecar.
    /// </summary>
    /// <param name="resource">The consuming project resource builder.</param>
    /// <param name="openBao">The OpenBao resources returned by <see cref="AddHexalithEventStoreOpenBao"/>.</param>
    /// <param name="openBaoComponent">The scoped <c>openbao</c> DAPR component resource.</param>
    /// <returns>The same project resource builder for chaining.</returns>
    public static IResourceBuilder<ProjectResource> WithHexalithEventStoreOpenBao(
        this IResourceBuilder<ProjectResource> resource,
        HexalithEventStoreOpenBaoResources openBao,
        IResourceBuilder<IDaprComponentResource> openBaoComponent)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(openBao);
        ArgumentNullException.ThrowIfNull(openBaoComponent);

        _ = resource
            .WaitFor(openBao.OpenBao)
            .WithEnvironment("HEXALITH_OPENBAO_MODE", openBao.ModeLabel);

        if (resource.Resource.TryGetLastAnnotation(out DaprSidecarAnnotation? sidecarAnnotation)
            && sidecarAnnotation is not null)
        {
            sidecarAnnotation.Sidecar.Annotations.Add(
                new DaprComponentReferenceAnnotation(openBaoComponent.Resource));
            sidecarAnnotation.Sidecar.Annotations.Add(
                new WaitAnnotation(openBao.OpenBao.Resource, WaitType.WaitUntilHealthy));
        }

        return resource;
    }

    private static (string DirectoryPath, string TokenFilePath) CreateProtectedTempTokenFile(string tokenValue)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("hexalith-openbao-dev-");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                directory.FullName,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        string tokenFilePath = Path.Combine(directory.FullName, "token");
        byte[] bytes = Encoding.UTF8.GetBytes(tokenValue);
        try
        {
            var streamOptions = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
            };
            if (!OperatingSystem.IsWindows())
            {
                streamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using FileStream stream = new(tokenFilePath, streamOptions);
            stream.Write(bytes, 0, bytes.Length);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }

        return (directory.FullName, tokenFilePath);
    }

    private static int ResolveHttpPort(string? configuredPort, int defaultPort)
    {
        if (string.IsNullOrWhiteSpace(configuredPort))
        {
            return defaultPort;
        }

        if (!int.TryParse(configuredPort.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port < 1024
            || port > 65535)
        {
            throw new ArgumentOutOfRangeException(
                nameof(configuredPort),
                "OpenBaoHttpPort must be an integer between 1024 and 65535.");
        }

        return port;
    }

    private static void ValidateOptions(HexalithEventStoreOpenBaoOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ResourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.EnableOpenBaoConfigurationKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.HttpPortConfigurationKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ImageRegistry);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ImageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ImageTag);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ImageSha256);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.HttpPort, 1024);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.HttpPort, 65535);
    }
}
