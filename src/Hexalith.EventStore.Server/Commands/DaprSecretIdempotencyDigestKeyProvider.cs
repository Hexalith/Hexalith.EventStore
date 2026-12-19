using System.Security.Cryptography;

using Dapr.Client;

using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.Server.Configuration;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Resolves a runtime-required digest key-ring map through the EventStore-owned DAPR OpenBao secret provider
/// with bounded in-memory caching, generation validation, buffer zeroization, and readiness tracking.
/// </summary>
public sealed class DaprSecretIdempotencyDigestKeyProvider : IIdempotencyDigestKeyProvider, IDisposable
{
    private readonly IApplicationSecretProvider _secretProvider;
    private readonly bool _ownsSecretProvider;
    private readonly IdempotencyAdmissionOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprSecretIdempotencyDigestKeyProvider"/> class using the shared
    /// <see cref="IApplicationSecretProvider"/> registered in dependency injection.
    /// </summary>
    /// <param name="secretProvider">The EventStore-owned DAPR secret provider.</param>
    /// <param name="options">The idempotency admission options.</param>
    [ActivatorUtilitiesConstructor]
    public DaprSecretIdempotencyDigestKeyProvider(
        IApplicationSecretProvider secretProvider,
        IOptions<IdempotencyAdmissionOptions> options)
    {
        _secretProvider = secretProvider ?? throw new ArgumentNullException(nameof(secretProvider));
        _ownsSecretProvider = false;
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprSecretIdempotencyDigestKeyProvider"/> class backed by a
    /// dedicated <see cref="DaprOpenBaoSecretProvider"/> wrapping <paramref name="daprClient"/>.
    /// </summary>
    /// <param name="daprClient">The injected DAPR client.</param>
    /// <param name="options">The idempotency admission options.</param>
    /// <param name="timeProvider">Optional time provider for bounded cache expiration.</param>
    public DaprSecretIdempotencyDigestKeyProvider(
        DaprClient daprClient,
        IOptions<IdempotencyAdmissionOptions> options,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        _secretProvider = new DaprOpenBaoSecretProvider(daprClient, options: null, timeProvider: timeProvider);
        _ownsSecretProvider = true;
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Builds the <see cref="SecretMapDescriptor"/> describing the configured idempotency digest key ring.
    /// </summary>
    /// <param name="options">The configured idempotency admission options.</param>
    /// <returns>The secret map descriptor.</returns>
    public static SecretMapDescriptor BuildDescriptor(IdempotencyAdmissionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var keys = new List<SecretMapKeySpec>
        {
            new(SecretMapDescriptor.GenerationKeyName, SecretValueShape.GenerationMarker, Required: true, Sensitive: false),
            new(options.ActiveDigestKeyVersion, SecretValueShape.Base64Key32Bytes, Required: true, Sensitive: true),
        };
        foreach (string readerVersion in options.ReaderDigestKeyVersions)
        {
            keys.Add(new SecretMapKeySpec(readerVersion, SecretValueShape.Base64Key32Bytes, Required: true, Sensitive: true));
        }

        return new SecretMapDescriptor(
            StoreName: options.DigestKeySecretStoreName,
            LogicalName: options.DigestKeySecretName,
            ExpectedKeys: keys,
            CacheMaxAge: TimeSpan.FromSeconds(options.DigestKeyCacheMaxAgeSeconds),
            RotationOverlap: TimeSpan.FromSeconds(options.DigestKeyRotationOverlapSeconds),
            ExpectedGeneration: options.DigestKeySecretGeneration,
            AllowExactDeclaredKeysOnly: false);
    }

    /// <inheritdoc/>
    public async ValueTask<IdempotencyDigestKeyRing> GetKeyRingAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || _options.DigestKeySource != IdempotencyDigestKeySource.DaprSecret)
        {
            throw new InvalidOperationException("The secret-backed idempotency digest key ring is unavailable.");
        }

        SecretMapDescriptor descriptor = BuildDescriptor(_options);
        SecretRetrievalResult retrieved;
        try
        {
            retrieved = await _secretProvider.GetSecretAsync(descriptor, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SecretRetrievalException ex) when (ex.FailureCategory is "invalid-generation" or "generation-mismatch")
        {
            throw new InvalidOperationException("The secret-backed idempotency digest key ring generation is invalid.");
        }
        catch (SecretRetrievalException ex) when (ex.FailureCategory is "missing-key" or "unexpected-key" or "invalid-shape")
        {
            throw new InvalidOperationException("The secret-backed idempotency digest key ring is invalid.");
        }
        catch (SecretRetrievalException)
        {
            throw new InvalidOperationException("The secret-backed idempotency digest key ring is unavailable.");
        }

        var decoded = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using (retrieved)
        {
            try
            {
                foreach (string version in new[] { _options.ActiveDigestKeyVersion }
                    .Concat(_options.ReaderDigestKeyVersions))
                {
                    if (!retrieved.TryCopySensitiveBytes(version, out byte[] keyBytes))
                    {
                        throw new InvalidOperationException("The secret-backed idempotency digest key ring is invalid.");
                    }

                    decoded.Add(version, keyBytes);
                }

                return new IdempotencyDigestKeyRing(
                    _options.ActiveDigestKeyVersion,
                    decoded,
                    _options.ReaderDigestKeyVersions);
            }
            finally
            {
                foreach (byte[] key in decoded.Values)
                {
                    CryptographicOperations.ZeroMemory(key);
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_ownsSecretProvider && _secretProvider is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
