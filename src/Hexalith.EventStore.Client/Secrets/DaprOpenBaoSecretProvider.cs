using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Secrets;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Client.Secrets;

/// <summary>
/// EventStore-owned DAPR secret provider backed exclusively by <see cref="DaprClient.GetSecretAsync(string, string, IReadOnlyDictionary{string, string}, CancellationToken)"/>
/// against the canonical <c>openbao</c> component. Enforces exact key/shape validation, non-secret generation tracking,
/// bounded in-memory caching shorter than rotation overlap, buffer zeroization on replacement/expiry, and fail-closed readiness.
/// </summary>
public sealed partial class DaprOpenBaoSecretProvider : IApplicationSecretProvider, IDisposable
{
    private readonly Func<DaprClient?> _daprClientResolver;
    private readonly DaprOpenBaoSecretProviderOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DaprOpenBaoSecretProvider> _logger;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lock> _cacheSyncs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CachedEntry> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ReadinessState> _readiness = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprOpenBaoSecretProvider"/> class.
    /// </summary>
    /// <param name="daprClient">The injected DAPR client.</param>
    /// <param name="options">Optional provider options.</param>
    /// <param name="timeProvider">Optional time provider for deterministic cache expiry and recheck testing.</param>
    /// <param name="logger">Optional logger emitting strictly value-free diagnostics.</param>
    public DaprOpenBaoSecretProvider(
        DaprClient daprClient,
        IOptions<DaprOpenBaoSecretProviderOptions>? options = null,
        TimeProvider? timeProvider = null,
        ILogger<DaprOpenBaoSecretProvider>? logger = null)
        : this(
            () => daprClient ?? throw new ArgumentNullException(nameof(daprClient)),
            options,
            timeProvider,
            logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
    }

    internal DaprOpenBaoSecretProvider(
        Func<DaprClient?> daprClientResolver,
        IOptions<DaprOpenBaoSecretProviderOptions>? options = null,
        TimeProvider? timeProvider = null,
        ILogger<DaprOpenBaoSecretProvider>? logger = null)
    {
        _daprClientResolver = daprClientResolver ?? throw new ArgumentNullException(nameof(daprClientResolver));
        _options = options?.Value ?? new DaprOpenBaoSecretProviderOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<DaprOpenBaoSecretProvider>.Instance;
    }

    /// <inheritdoc/>
    public async ValueTask<SecretRetrievalResult> GetSecretAsync(
        SecretMapDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(descriptor);
        ValidateDescriptor(descriptor);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (TryGetValidCachedClone(descriptor, now, out SecretRetrievalResult? fastHit))
        {
            return fastHit!;
        }

        SemaphoreSlim gate = _locks.GetOrAdd(descriptor.LogicalName, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            now = _timeProvider.GetUtcNow();
            if (TryGetValidCachedClone(descriptor, now, out SecretRetrievalResult? lockedHit))
            {
                return lockedHit!;
            }

            // Always evict and zero any expired cached entry before refreshing so an expired secret
            // can never remain in memory or be served on a failed refresh.
            EvictIfExpired(descriptor.LogicalName, now);

            DaprClient? daprClient = _daprClientResolver();
            if (daprClient is null)
            {
                RecordFailure(descriptor.LogicalName, "store-unavailable", now);
                throw new SecretRetrievalException(
                    descriptor.LogicalName,
                    "store-unavailable",
                    $"Secret '{descriptor.LogicalName}' cannot be resolved because no DAPR client is registered.");
            }

            Dictionary<string, string> rawMap;
            try
            {
                // Call ONLY GetSecretAsync with no version_id metadata (serving-path pinning forbidden).
                rawMap = await daprClient.GetSecretAsync(
                    descriptor.StoreName,
                    descriptor.LogicalName,
                    metadata: null,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                string failureCategory = ClassifyDaprFailure(ex);
                RecordFailure(descriptor.LogicalName, failureCategory, now);
                LogSecretFailure(_logger, descriptor.LogicalName, failureCategory);
                throw new SecretRetrievalException(
                    descriptor.LogicalName,
                    failureCategory,
                    $"Secret '{descriptor.LogicalName}' could not be retrieved from DAPR store '{descriptor.StoreName}' ({failureCategory}).");
            }

            SecretRetrievalResult validated;
            try
            {
                validated = ValidateAndBuildResult(descriptor, rawMap, now);
            }
            catch (SecretRetrievalException ex)
            {
                RecordFailure(descriptor.LogicalName, ex.FailureCategory, now);
                LogSecretFailure(_logger, descriptor.LogicalName, ex.FailureCategory);
                throw;
            }

            SecretRetrievalResult callerClone = SwapCachedEntry(descriptor, validated, now);
            LogSecretRefreshed(_logger, descriptor.LogicalName, validated.Generation, validated.ExpiresAtUtc);
            return callerClone;
        }
        finally
        {
            _ = gate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask<SecretReadinessSnapshot> ValidateReadinessAsync(
        SecretMapDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(descriptor);
        ValidateDescriptor(descriptor);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string descriptorFingerprint = ComputeDescriptorFingerprint(descriptor);
        Lock cacheSync = _cacheSyncs.GetOrAdd(descriptor.LogicalName, static _ => new Lock());
        lock (cacheSync)
        {
            if (_cache.TryGetValue(descriptor.LogicalName, out CachedEntry? cached))
            {
                DateTimeOffset effectiveExpiry = GetEffectiveExpiry(cached, descriptor);
                if (now < effectiveExpiry
                    && string.Equals(cached.DescriptorFingerprint, descriptorFingerprint, StringComparison.Ordinal)
                    && (descriptor.ExpectedGeneration is null
                        || string.Equals(cached.Result.Generation, descriptor.ExpectedGeneration, StringComparison.Ordinal)))
                {
                    return new SecretReadinessSnapshot(
                        descriptor.LogicalName,
                        IsReady: true,
                        AcknowledgedGeneration: cached.Result.Generation,
                        LastSuccessfulRefreshUtc: cached.Result.RetrievedAtUtc,
                        CacheExpiresAtUtc: effectiveExpiry,
                        FailureCategory: null);
                }

                // Expired or incompatible entry immediately marks readiness unhealthy and zeroes expired buffers.
                if (now >= effectiveExpiry && _cache.TryRemove(descriptor.LogicalName, out CachedEntry? expired))
                {
                    expired.Result.Dispose();
                }
            }
        }

        if (_readiness.TryGetValue(descriptor.LogicalName, out ReadinessState? currentState)
            && !currentState.Snapshot.IsReady
            && currentState.NextRecheckAfterUtc is DateTimeOffset nextRecheck
            && now < nextRecheck)
        {
            return currentState.Snapshot;
        }

        try
        {
            using SecretRetrievalResult retrieved = await GetSecretAsync(descriptor, cancellationToken).ConfigureAwait(false);
            return new SecretReadinessSnapshot(
                descriptor.LogicalName,
                IsReady: true,
                AcknowledgedGeneration: retrieved.Generation,
                LastSuccessfulRefreshUtc: retrieved.RetrievedAtUtc,
                CacheExpiresAtUtc: retrieved.ExpiresAtUtc,
                FailureCategory: null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SecretRetrievalException ex)
        {
            return _readiness.TryGetValue(descriptor.LogicalName, out ReadinessState? failedState)
                ? failedState.Snapshot
                : new SecretReadinessSnapshot(
                    descriptor.LogicalName,
                    IsReady: false,
                    AcknowledgedGeneration: null,
                    LastSuccessfulRefreshUtc: null,
                    CacheExpiresAtUtc: null,
                    FailureCategory: ex.FailureCategory);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyCollection<SecretReadinessSnapshot> GetReadinessSnapshots()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var snapshots = new List<SecretReadinessSnapshot>(_readiness.Count);
        foreach ((string logicalName, ReadinessState state) in _readiness)
        {
            SecretReadinessSnapshot snapshot = state.Snapshot;
            if (snapshot.IsReady && snapshot.CacheExpiresAtUtc is DateTimeOffset expiresAt && now >= expiresAt)
            {
                EvictIfExpired(logicalName, now);
                snapshots.Add(snapshot with
                {
                    IsReady = false,
                    AcknowledgedGeneration = null,
                    CacheExpiresAtUtc = null,
                    FailureCategory = "expired",
                });
            }
            else
            {
                snapshots.Add(snapshot);
            }
        }

        return snapshots;
    }

    /// <inheritdoc/>
    public void Invalidate(string logicalName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalName);
        EvictAndZero(logicalName);
        DateTimeOffset? lastRefresh = _readiness.TryGetValue(logicalName, out ReadinessState? existing)
            ? existing.Snapshot.LastSuccessfulRefreshUtc
            : null;
        _readiness[logicalName] = new ReadinessState(
            new SecretReadinessSnapshot(
                logicalName,
                IsReady: false,
                AcknowledgedGeneration: null,
                LastSuccessfulRefreshUtc: lastRefresh,
                CacheExpiresAtUtc: null,
                FailureCategory: "invalidated"),
            NextRecheckAfterUtc: null);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (string key in _cache.Keys)
        {
            Lock cacheSync = _cacheSyncs.GetOrAdd(key, static _ => new Lock());
            lock (cacheSync)
            {
                if (_cache.TryRemove(key, out CachedEntry? entry))
                {
                    entry.Result.Dispose();
                }
            }
        }

        foreach (SemaphoreSlim gate in _locks.Values)
        {
            gate.Dispose();
        }

        _locks.Clear();
    }

    private void ValidateDescriptor(SecretMapDescriptor descriptor)
    {
        if (!string.Equals(_options.StoreName, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal)
            || !string.Equals(descriptor.StoreName, _options.StoreName, StringComparison.Ordinal))
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-store-name",
                $"DAPR secret store must be '{SecretMapDescriptor.CanonicalOpenBaoStoreName}'.");
        }

        if (string.IsNullOrWhiteSpace(descriptor.LogicalName) || !LogicalNameRegex().IsMatch(descriptor.LogicalName))
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-descriptor",
                "Logical secret name must be a valid non-empty store-relative identifier.");
        }

        if (descriptor.CacheMaxAge <= TimeSpan.Zero || descriptor.RotationOverlap <= TimeSpan.Zero)
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-descriptor",
                "CacheMaxAge and RotationOverlap must both be positive durations.");
        }

        if (descriptor.CacheMaxAge >= descriptor.RotationOverlap)
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-descriptor",
                "CacheMaxAge must be strictly shorter than RotationOverlap.");
        }

        if (descriptor.ExpectedKeys is null || descriptor.ExpectedKeys.Count == 0)
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-descriptor",
                "ExpectedKeys must declare at least one secret map key.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (SecretMapKeySpec spec in descriptor.ExpectedKeys)
        {
            if (string.IsNullOrWhiteSpace(spec.Name) || !seen.Add(spec.Name))
            {
                throw new SecretRetrievalException(
                    descriptor.LogicalName,
                    "invalid-descriptor",
                    "ExpectedKeys must contain unique non-empty key names.");
            }
        }
    }

    private bool TryGetValidCachedClone(
        SecretMapDescriptor descriptor,
        DateTimeOffset now,
        out SecretRetrievalResult? clone)
    {
        string descriptorFingerprint = ComputeDescriptorFingerprint(descriptor);
        Lock cacheSync = _cacheSyncs.GetOrAdd(descriptor.LogicalName, static _ => new Lock());
        lock (cacheSync)
        {
            if (_cache.TryGetValue(descriptor.LogicalName, out CachedEntry? entry))
            {
                DateTimeOffset effectiveExpiry = GetEffectiveExpiry(entry, descriptor);
                if (now < effectiveExpiry
                    && string.Equals(entry.DescriptorFingerprint, descriptorFingerprint, StringComparison.Ordinal)
                    && (descriptor.ExpectedGeneration is null
                        || string.Equals(entry.Result.Generation, descriptor.ExpectedGeneration, StringComparison.Ordinal)))
                {
                    clone = entry.Result.Clone();
                    return true;
                }
            }
        }

        clone = null;
        return false;
    }

    private static DateTimeOffset GetEffectiveExpiry(CachedEntry entry, SecretMapDescriptor descriptor)
    {
        DateTimeOffset descriptorExpiry = entry.Result.RetrievedAtUtc.Add(descriptor.CacheMaxAge);
        return descriptorExpiry < entry.ExpiresAtUtc ? descriptorExpiry : entry.ExpiresAtUtc;
    }

    private static string ComputeDescriptorFingerprint(SecretMapDescriptor descriptor)
    {
        string keysPart = string.Join(
            '|',
            descriptor.ExpectedKeys
                .OrderBy(static k => k.Name, StringComparer.Ordinal)
                .Select(static k => $"{k.Name}:{(int)k.Shape}:{k.Required}:{k.Sensitive}"));
        return $"{descriptor.StoreName}|{descriptor.AllowExactDeclaredKeysOnly}|{keysPart}";
    }

    private static SecretRetrievalResult ValidateAndBuildResult(
        SecretMapDescriptor descriptor,
        Dictionary<string, string>? rawMap,
        DateTimeOffset now)
    {
        if (rawMap is null || rawMap.Count == 0)
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "missing-key",
                $"Secret map '{descriptor.LogicalName}' was empty or missing.");
        }

        if (!rawMap.TryGetValue(SecretMapDescriptor.GenerationKeyName, out string? generation)
            || string.IsNullOrWhiteSpace(generation)
            || !GenerationRegex().IsMatch(generation))
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "invalid-generation",
                $"Secret map '{descriptor.LogicalName}' is missing a valid non-secret generation marker.");
        }

        if (descriptor.ExpectedGeneration is not null
            && !string.Equals(generation, descriptor.ExpectedGeneration, StringComparison.Ordinal))
        {
            throw new SecretRetrievalException(
                descriptor.LogicalName,
                "generation-mismatch",
                $"Secret map '{descriptor.LogicalName}' generation did not match the required generation.");
        }

        var declaredKeyNames = new HashSet<string>(StringComparer.Ordinal)
        {
            SecretMapDescriptor.GenerationKeyName,
        };
        foreach (SecretMapKeySpec spec in descriptor.ExpectedKeys)
        {
            _ = declaredKeyNames.Add(spec.Name);
        }

        if (descriptor.AllowExactDeclaredKeysOnly)
        {
            foreach (string actualKey in rawMap.Keys)
            {
                if (!declaredKeyNames.Contains(actualKey))
                {
                    throw new SecretRetrievalException(
                        descriptor.LogicalName,
                        "unexpected-key",
                        $"Secret map '{descriptor.LogicalName}' contained an undeclared key.");
                }
            }
        }

        var sensitive = new Dictionary<string, SecretBuffer>(StringComparer.Ordinal);
        var publicMetadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SecretMapDescriptor.GenerationKeyName] = generation,
        };

        try
        {
            foreach (SecretMapKeySpec spec in descriptor.ExpectedKeys)
            {
                if (string.Equals(spec.Name, SecretMapDescriptor.GenerationKeyName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!rawMap.TryGetValue(spec.Name, out string? rawValue))
                {
                    if (spec.Required)
                    {
                        throw new SecretRetrievalException(
                            descriptor.LogicalName,
                            "missing-key",
                            $"Secret map '{descriptor.LogicalName}' is missing required key '{spec.Name}'.");
                    }

                    continue;
                }

                ValidateKeyShape(descriptor.LogicalName, spec, rawValue, sensitive, publicMetadata);
            }

            return new SecretRetrievalResult(
                descriptor.LogicalName,
                generation,
                now,
                now.Add(descriptor.CacheMaxAge),
                sensitive,
                publicMetadata);
        }
        catch
        {
            foreach (SecretBuffer buffer in sensitive.Values)
            {
                buffer.Dispose();
            }

            throw;
        }
    }

    private static void ValidateKeyShape(
        string logicalName,
        SecretMapKeySpec spec,
        string rawValue,
        Dictionary<string, SecretBuffer> sensitive,
        Dictionary<string, string> publicMetadata)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            throw new SecretRetrievalException(
                logicalName,
                "invalid-shape",
                $"Secret map '{logicalName}' key '{spec.Name}' is blank.");
        }

        switch (spec.Shape)
        {
            case SecretValueShape.Base64Key32Bytes:
            {
                byte[] decoded;
                try
                {
                    decoded = Convert.FromBase64String(rawValue);
                }
                catch (FormatException)
                {
                    throw new SecretRetrievalException(
                        logicalName,
                        "invalid-shape",
                        $"Secret map '{logicalName}' key '{spec.Name}' is not valid Base64.");
                }

                try
                {
                    if (decoded.Length < 32)
                    {
                        throw new SecretRetrievalException(
                            logicalName,
                            "invalid-shape",
                            $"Secret map '{logicalName}' key '{spec.Name}' must be at least 32 decoded bytes.");
                    }

                    sensitive[spec.Name] = new SecretBuffer(decoded);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(decoded);
                }

                break;
            }

            case SecretValueShape.PemPrivateKey:
                if (!rawValue.Contains("-----BEGIN", StringComparison.Ordinal)
                    || !rawValue.Contains("PRIVATE KEY-----", StringComparison.Ordinal))
                {
                    throw new SecretRetrievalException(
                        logicalName,
                        "invalid-shape",
                        $"Secret map '{logicalName}' key '{spec.Name}' must be a PEM private key.");
                }

                sensitive[spec.Name] = SecretBuffer.FromUtf8(rawValue);
                break;

            case SecretValueShape.PemPublicKey:
                if (!rawValue.Contains("-----BEGIN", StringComparison.Ordinal)
                    || !rawValue.Contains("PUBLIC KEY-----", StringComparison.Ordinal)
                    || rawValue.Contains("PRIVATE KEY", StringComparison.Ordinal))
                {
                    throw new SecretRetrievalException(
                        logicalName,
                        "invalid-shape",
                        $"Secret map '{logicalName}' key '{spec.Name}' must be a PEM public key without private material.");
                }

                if (spec.Sensitive)
                {
                    sensitive[spec.Name] = SecretBuffer.FromUtf8(rawValue);
                }
                else
                {
                    publicMetadata[spec.Name] = rawValue;
                }

                break;

            case SecretValueShape.GenerationMarker:
                if (!GenerationRegex().IsMatch(rawValue))
                {
                    throw new SecretRetrievalException(
                        logicalName,
                        "invalid-generation",
                        $"Secret map '{logicalName}' key '{spec.Name}' is not a valid generation identifier.");
                }

                publicMetadata[spec.Name] = rawValue;
                break;

            case SecretValueShape.NonSecretText:
                if (spec.Sensitive)
                {
                    sensitive[spec.Name] = SecretBuffer.FromUtf8(rawValue);
                }
                else
                {
                    publicMetadata[spec.Name] = rawValue;
                }

                break;

            case SecretValueShape.ConnectionString:
            case SecretValueShape.OpaqueSecret:
                if (spec.Sensitive)
                {
                    sensitive[spec.Name] = SecretBuffer.FromUtf8(rawValue);
                }
                else
                {
                    publicMetadata[spec.Name] = rawValue;
                }

                break;

            default:
                throw new SecretRetrievalException(
                    logicalName,
                    "invalid-shape",
                    $"Secret map '{logicalName}' key '{spec.Name}' declared an unsupported shape.");
        }
    }

    private SecretRetrievalResult SwapCachedEntry(SecretMapDescriptor descriptor, SecretRetrievalResult nextResult, DateTimeOffset now)
    {
        string logicalName = descriptor.LogicalName;
        var next = new CachedEntry(nextResult, nextResult.ExpiresAtUtc, ComputeDescriptorFingerprint(descriptor));
        SecretRetrievalResult callerClone;
        Lock cacheSync = _cacheSyncs.GetOrAdd(logicalName, static _ => new Lock());
        lock (cacheSync)
        {
            if (_cache.TryGetValue(logicalName, out CachedEntry? prior))
            {
                _cache[logicalName] = next;
                prior.Result.Dispose();
            }
            else
            {
                _cache[logicalName] = next;
            }

            callerClone = nextResult.Clone();
        }

        _readiness[logicalName] = new ReadinessState(
            new SecretReadinessSnapshot(
                logicalName,
                IsReady: true,
                AcknowledgedGeneration: nextResult.Generation,
                LastSuccessfulRefreshUtc: now,
                CacheExpiresAtUtc: nextResult.ExpiresAtUtc,
                FailureCategory: null),
            NextRecheckAfterUtc: null);
        return callerClone;
    }

    private void RecordFailure(string logicalName, string failureCategory, DateTimeOffset now)
    {
        // Fail closed: remove and zero any stale entry so failed refresh can never reuse expired material.
        EvictAndZero(logicalName);

        DateTimeOffset? lastRefresh = _readiness.TryGetValue(logicalName, out ReadinessState? existing)
            ? existing.Snapshot.LastSuccessfulRefreshUtc
            : null;
        TimeSpan recheckDelay = _options.FailedRefreshRecheckInterval > TimeSpan.Zero
            ? _options.FailedRefreshRecheckInterval
            : TimeSpan.FromSeconds(5);

        _readiness[logicalName] = new ReadinessState(
            new SecretReadinessSnapshot(
                logicalName,
                IsReady: false,
                AcknowledgedGeneration: null,
                LastSuccessfulRefreshUtc: lastRefresh,
                CacheExpiresAtUtc: null,
                FailureCategory: failureCategory),
            NextRecheckAfterUtc: now.Add(recheckDelay));
    }

    private void EvictIfExpired(string logicalName, DateTimeOffset now)
    {
        Lock cacheSync = _cacheSyncs.GetOrAdd(logicalName, static _ => new Lock());
        lock (cacheSync)
        {
            if (_cache.TryGetValue(logicalName, out CachedEntry? existing)
                && now >= existing.ExpiresAtUtc
                && _cache.TryRemove(logicalName, out CachedEntry? removed))
            {
                removed.Result.Dispose();
            }
        }
    }

    private void EvictAndZero(string logicalName)
    {
        Lock cacheSync = _cacheSyncs.GetOrAdd(logicalName, static _ => new Lock());
        lock (cacheSync)
        {
            if (_cache.TryRemove(logicalName, out CachedEntry? removed))
            {
                removed.Result.Dispose();
            }
        }
    }

    private static string ClassifyDaprFailure(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            string message = current.Message;
            if (message.Contains("PermissionDenied", StringComparison.OrdinalIgnoreCase)
                || message.Contains("access denied", StringComparison.OrdinalIgnoreCase)
                || message.Contains("forbidden", StringComparison.OrdinalIgnoreCase)
                || message.Contains("not allowed", StringComparison.OrdinalIgnoreCase)
                || message.Contains("access is denied", StringComparison.OrdinalIgnoreCase)
                || message.Contains("403", StringComparison.OrdinalIgnoreCase))
            {
                return "access-denied";
            }
        }

        return "store-unavailable";
    }

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._/-]{0,127}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LogicalNameRegex();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._:-]{0,127}\z", RegexOptions.CultureInvariant)]
    private static partial Regex GenerationRegex();

    [LoggerMessage(
        EventId = 7601,
        Level = LogLevel.Information,
        Message = "Refreshed DAPR secret map: LogicalName={LogicalName}, Generation={Generation}, CacheExpiresAtUtc={CacheExpiresAtUtc:O}.")]
    private static partial void LogSecretRefreshed(
        ILogger logger,
        string logicalName,
        string generation,
        DateTimeOffset cacheExpiresAtUtc);

    [LoggerMessage(
        EventId = 7602,
        Level = LogLevel.Warning,
        Message = "Failed to refresh DAPR secret map: LogicalName={LogicalName}, FailureCategory={FailureCategory}.")]
    private static partial void LogSecretFailure(
        ILogger logger,
        string logicalName,
        string failureCategory);

    private sealed record CachedEntry(
        SecretRetrievalResult Result,
        DateTimeOffset ExpiresAtUtc,
        string DescriptorFingerprint);

    private sealed record ReadinessState(SecretReadinessSnapshot Snapshot, DateTimeOffset? NextRecheckAfterUtc);
}
