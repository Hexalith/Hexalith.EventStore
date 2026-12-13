
using System.Text.Json;
using System.Text.RegularExpressions;

using Dapr.Client;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.DomainServices;
/// <summary>
/// Resolves domain service registrations from the DAPR config store.
/// Encapsulates config store lookup logic (AC #1, #7).
/// </summary>
/// <remarks>
/// <para><b>DEPLOYMENT SECURITY (Red Team H1):</b> The DAPR sidecar (port 3500) must be network-isolated
/// to the pod/container. Direct sidecar access bypasses HTTP security layers 1-4 (API gateway, JWT auth,
/// rate limiting, request validation). Use Kubernetes NetworkPolicy or equivalent to restrict sidecar access
/// to the EventStore container only.</para>
/// <para><b>DEPLOYMENT SECURITY (Red Team H2):</b> Config store write access must be restricted to
/// admin service accounts only. Config store poisoning can redirect domain service registrations to
/// malicious endpoints. Use DAPR component-level RBAC or infrastructure-level access controls to ensure
/// only authorized operators can write to the config store.</para>
/// <para><b>BLOCKING:</b> Story 5.1 (DAPR ACLs) is required before production multi-tenant deployments.
/// Without DAPR app-level access policies, any sidecar-accessible service can invoke any other service.</para>
/// </remarks>
public partial class DomainServiceResolver : IDomainServiceResolver {
    private DaprClient daprClient { get; }
    private IOptions<DomainServiceOptions> options { get; }
    private ILogger<DomainServiceResolver> logger { get; }
    private Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority { get; }

    /// <summary>Creates a catalog-enforced runtime entry point.</summary>
    public DomainServiceResolver(
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority authority,
        DaprClient daprClient,
        IOptions<DomainServiceOptions> options,
        ILogger<DomainServiceResolver> logger)
        : this(daprClient, options, logger, authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
    }

    /// <summary>Explicit friend-only composition seam for existing isolated protocol tests.</summary>
    internal DomainServiceResolver(
        DaprClient daprClient,
        IOptions<DomainServiceOptions> options,
        ILogger<DomainServiceResolver> logger,
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority = null)
    {
        this.daprClient = daprClient;
        this.options = options;
        this.logger = logger;
        this.catalogAuthority = catalogAuthority;

    }

    private const int MaxDomainNameLength = 64;

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex DomainNameRegex();

    /// <inheritdoc/>
    public async Task<DomainServiceRegistration?> ResolveAsync(
        string tenantId, string domain, string version = "v1", CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        ValidateDomainName(domain);

        // Normalize and validate version format (ADR-4)
        version = version.ToLowerInvariant();
        DaprDomainServiceInvoker.ValidateVersionFormat(version);

        if (catalogAuthority is not null)
        {
            var lease = await Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogAuthority
                .AcquireOrBorrowScopeAsync(catalogAuthority, cancellationToken)
                .ConfigureAwait(false);
            await using var catalogRelease = lease.ConfigureAwait(false);
            var envelope = lease.Snapshot.Envelope;
            var targets = envelope.Routes
                .Where(route => route.ContractVersion == version
                    && (route.ResolverTenantPattern is null or "*" || route.ResolverTenantPattern == tenantId))
                .Join(
                    envelope.Declarations.Where(declaration => declaration.Domain == domain && declaration.Kind == "command"),
                    route => route.RouteId,
                    declaration => declaration.RouteId,
                    (route, declaration) => (Route: route, Declaration: declaration))
                .GroupBy(static match => (match.Route.AppId, match.Route.Method, match.Route.ContractVersion))
                .Select(group => new DomainServiceRegistration(
                    group.Key.AppId,
                    group.Key.Method,
                    tenantId,
                    domain,
                    group.Key.ContractVersion)
                {
                    SupportsSafeDenial = group.All(static match => match.Declaration.Execution?.SupportsSafeDenial == true),
                })
                .ToArray();
            return targets.Length == 1 ? targets[0]
                : throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("A domain-only lookup cannot select an undeclared or ambiguous committed target.");
        }

        string configKey = $"{tenantId}:{domain}:{version}";

        // Check static registrations first (local dev/testing).
        // Try both colon-separated (canonical) and pipe-separated (config-friendly) key formats.
        // .NET configuration binding treats colons as section separators, so JSON/env-var-based
        // registrations must use a pipe '|' separator instead.
        string configFriendlyKey = $"{tenantId}|{domain}|{version}";

        if (options.Value.Registrations.TryGetValue(configKey, out DomainServiceRegistration? staticRegistration)
            || options.Value.Registrations.TryGetValue(configFriendlyKey, out staticRegistration)) {
            logger.LogDebug(
                "Resolved domain service from static registration: AppId={AppId}, Method={MethodName}, ConfigKey={ConfigKey}",
                staticRegistration.AppId,
                staticRegistration.MethodName,
                configKey);
            return staticRegistration;
        }

        // Wildcard tenant fallback: "*|domain|version" matches any tenant for the given domain.
        // Allows a single registration to cover all current and future tenants — useful for
        // dev/test sample apps that host multiple domains under one DAPR app-id (which would
        // otherwise force one static registration per tenant). Exact registrations always win
        // over wildcard. The returned record is rewritten with the actual tenantId so downstream
        // invokers see the real tenant rather than the literal "*".
        string wildcardKey = $"*|{domain}|{version}";
        if (options.Value.Registrations.TryGetValue(wildcardKey, out DomainServiceRegistration? wildcardRegistration)) {
            logger.LogDebug(
                "Resolved domain service from wildcard tenant registration: AppId={AppId}, Method={MethodName}, WildcardKey={WildcardKey}, TenantId={TenantId}",
                wildcardRegistration.AppId,
                wildcardRegistration.MethodName,
                wildcardKey,
                tenantId);
            return wildcardRegistration with { TenantId = tenantId };
        }

        // K8s-sanitized wildcard fallback: "wildcard_domain_version" matches the same intent as
        // "*|domain|version" but uses alphanumeric+underscore only. Kubernetes ConfigMap data keys
        // (regex ^[A-Za-z0-9_.-]+$) and Pod container env names (regex ^[A-Za-z_][A-Za-z0-9_]*$)
        // both reject '*' and '|'. Manifest-emitted configuration must therefore use the sanitized
        // form. The mapping is a 1:1 textual substitution ("*|" → "wildcard_", "|" → "_") so the
        // semantic remains wildcard-tenant-for-this-domain-and-version. Exact and pipe-form
        // registrations still win over the sanitized form per lookup order above.
        string sanitizedWildcardKey = CreateSanitizedWildcardKey(domain, version);
        if (options.Value.Registrations.TryGetValue(sanitizedWildcardKey, out DomainServiceRegistration? sanitizedWildcardRegistration)) {
            logger.LogDebug(
                "Resolved domain service from sanitized wildcard registration: AppId={AppId}, Method={MethodName}, SanitizedKey={SanitizedKey}, TenantId={TenantId}",
                sanitizedWildcardRegistration.AppId,
                sanitizedWildcardRegistration.MethodName,
                sanitizedWildcardKey,
                tenantId);
            return sanitizedWildcardRegistration with { TenantId = tenantId };
        }

        // Try DAPR config store lookup only if explicitly configured (opt-in override).
        // When ConfigStoreName is null/empty, convention-based routing is used directly.
        if (!string.IsNullOrWhiteSpace(options.Value.ConfigStoreName)) {
            try {
                logger.LogDebug(
                    "Resolving domain service: ConfigKey={ConfigKey}, ConfigStore={ConfigStore}, Version={Version}",
                    configKey,
                    options.Value.ConfigStoreName,
                    version);

                GetConfigurationResponse configResponse = await daprClient
                    .GetConfiguration(
                        options.Value.ConfigStoreName,
                        [configKey],
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);

                if (configResponse.Items.TryGetValue(configKey, out ConfigurationItem? configItem) &&
                    !string.IsNullOrWhiteSpace(configItem.Value)) {
                    DomainServiceRegistration? registration;
                    try {
                        registration = JsonSerializer.Deserialize<DomainServiceRegistration>(configItem.Value);
                    }
                    catch (JsonException ex) {
                        logger.LogError(
                            ex,
                            "Failed to deserialize domain service registration: Tenant={TenantId}, Domain={Domain}, ConfigKey={ConfigKey}, RawValue={RawValue}",
                            tenantId,
                            domain,
                            configKey,
                            configItem.Value);
                        throw new DomainServiceException(
                            $"Domain service registration for tenant '{tenantId}', domain '{domain}' has corrupted configuration (key: '{configKey}'). Verify config store contents.",
                            ex);
                    }

                    if (registration is not null) {
                        logger.LogDebug(
                            "Resolved domain service: AppId={AppId}, Method={MethodName}, Tenant={TenantId}, Domain={Domain}",
                            registration.AppId,
                            registration.MethodName,
                            tenantId,
                            domain);
                        return registration;
                    }
                }
            }
            catch (Exception ex) when (ex is not DomainServiceException and not OperationCanceledException) {
                // Config store unavailable — fall through to convention-based resolution.
                logger.LogDebug(
                    ex,
                    "Config store lookup failed, falling back to convention: Tenant={TenantId}, Domain={Domain}, ConfigKey={ConfigKey}",
                    tenantId,
                    domain,
                    configKey);
            }
        }

        // Convention-based fallback: route to DAPR app whose ID matches the domain name,
        // using the standard "process" method. This allows domain services to be discovered
        // transparently by naming convention without explicit registration.
        logger.LogDebug(
            "Resolved domain service by convention: AppId={AppId}, Method=process, Tenant={TenantId}, Domain={Domain}",
            domain,
            tenantId,
            domain);
        return new DomainServiceRegistration(
            AppId: domain,
            MethodName: "process",
            TenantId: tenantId,
            Domain: domain,
            Version: version);
    }

    internal static string CreateSanitizedWildcardKey(string domain, string version) {
        ValidateDomainName(domain);
        DaprDomainServiceInvoker.ValidateVersionFormat(version);
        return $"wildcard_{domain}_{version}";
    }

    private static void ValidateDomainName(string domain) {
        if (domain.Length > MaxDomainNameLength) {
            throw new ArgumentException(
                $"Invalid domain service domain '{domain}'. Domain cannot exceed {MaxDomainNameLength} characters.",
                nameof(domain));
        }

        if (!DomainNameRegex().IsMatch(domain)) {
            throw new ArgumentException(
                $"Invalid domain service domain '{domain}'. Domain must match pattern '^[a-z0-9]([a-z0-9-]*[a-z0-9])?$' (lowercase alphanumeric plus hyphens, no underscores).",
                nameof(domain));
        }
    }
}
