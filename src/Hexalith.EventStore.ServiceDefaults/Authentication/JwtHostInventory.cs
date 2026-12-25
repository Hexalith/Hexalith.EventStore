using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Inspects the effective named options after ASP.NET post-configuration and on each readiness probe.</summary>
public sealed partial class JwtHostInventory(
    IHostEnvironment environment,
    IConfiguration configuration,
    IAuthenticationSchemeProvider schemes,
    IOptionsMonitor<JwtBearerOptions> bearer,
    IOptionsMonitor<WorkloadAuthenticationOptions> workloads,
    IEnumerable<WorkloadSchemeRegistration> registrations,
    IEnumerable<JwtResourceReceiver> resourceReceivers,
    ILogger<JwtHostInventory> logger) : IHostedService, IHealthCheck
{
    private readonly HashSet<string> _workloadSchemes = registrations.Select(item => item.SchemeName).ToHashSet(StringComparer.Ordinal);
    private readonly HashSet<string> _resourceSchemes = resourceReceivers.Select(item => item.SchemeName).ToHashSet(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string>? _startup;

    /// <summary>Gets the startup report, keyed by scheme and profile. Values never include signing material.</summary>
    public IReadOnlyDictionary<string, string> Report => _startup ?? throw new InvalidOperationException("JWT inventory has not started.");

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _startup = await InspectAsync().ConfigureAwait(false);
        foreach ((string name, string digest) in _startup)
        {
            JwtBearerOptions options = bearer.Get(name[..name.LastIndexOf('/')]);
            string mode = $"{environment.EnvironmentName}-{(options.Authority is null ? "symmetric" : "authority")}";
            LogContract(logger, environment.ApplicationName, mode, JwtBearerAuthenticationContract.Version,
                JwtBearerAuthenticationContract.Fingerprint, name, digest);
        }
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            IReadOnlyDictionary<string, string> current = await InspectAsync().ConfigureAwait(false);
            if (_startup is not null && _startup.SequenceEqual(current)
                && (environment.IsDevelopment() || !current.Values.Contains("unavailable")))
            {
                return HealthCheckResult.Healthy();
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or OptionsValidationException or ArgumentException)
        {
            // Diagnostics must not include malformed configuration, keys or tokens.
        }

        return HealthCheckResult.Unhealthy("JWT inventory or configuration changed.");
    }

    private async Task<IReadOnlyDictionary<string, string>> InspectAsync()
    {
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var required = new HashSet<string>(_workloadSchemes, StringComparer.Ordinal);
        required.UnionWith(_resourceSchemes);
        if (!required.Contains(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)
            || environment.ApplicationName == "Hexalith.Tenants")
        {
            required.Add(JwtBearerDefaults.AuthenticationScheme);
        }

        foreach (AuthenticationScheme scheme in await schemes.GetAllSchemesAsync().ConfigureAwait(false))
        {
            if (!typeof(JwtBearerHandler).IsAssignableFrom(scheme.HandlerType)) continue;
            JwtBearerOptions options = bearer.Get(scheme.Name);
            bool workload = _workloadSchemes.Contains(scheme.Name);
            if (JwtBearerAuthenticationContract.IsDisabled(options)) continue;
            if (workload && !ConfigureWorkloadJwtBearerOptions.IsConfigured(options)
                && options.EventsType == typeof(WorkloadJwtBearerEvents)
                && options.TokenValidationParameters.PropertyBag is { } bag
                && bag.TryGetValue(ConfigureWorkloadJwtBearerOptions.ConfiguredMarkerKey, out object? marker)
                && marker is false)
            {
                // A disabled receiver cannot authenticate. Keep the existing startup diagnostics available,
                // but an unconfigured workload must never report non-Development readiness.
                required.Remove(scheme.Name);
                entries.Add($"{scheme.Name}/{JwtBearerAuthenticationContract.Workload}", "unavailable");
                continue;
            }

            required.Remove(scheme.Name);
            Add(workload ? JwtBearerAuthenticationContract.Workload : JwtBearerAuthenticationContract.Human);
            if (workload && workloads.Get(scheme.Name).GetConfigurationFailure() is not null)
            {
                entries[$"{scheme.Name}/{JwtBearerAuthenticationContract.Workload}"] = "unavailable";
            }

            if (_resourceSchemes.Contains(scheme.Name) && (workload || options.Authority is not null))
            {
                Add(JwtBearerAuthenticationContract.Resource);
            }

            void Add(string profile)
            {
                string key = $"{scheme.Name}/{profile}";
                string digest = JwtBearerAuthenticationContract.ConfigurationFingerprint(options, environment, scheme.Name, profile,
                    workload ? workloads.Get(scheme.Name) : null);
                if (configuration[$"Authentication:JwtInventory:Profiles:{key}"] is { } expected && digest != expected)
                {
                    throw new InvalidOperationException($"JWT configuration fingerprint mismatch for '{key}'.");
                }

                entries.Add(key, $"{JwtBearerAuthenticationContract.ProfileFingerprint(profile)}/{digest}");
            }
        }

        IConfigurationSection pins = configuration.GetSection("Authentication:JwtInventory:Profiles");
        if (required.Count != 0
            || (entries.Count == 0 && !environment.IsDevelopment())
            || (pins.Exists() && (entries.Keys.Any(key => pins[key] is null)
                || pins.GetChildren().Any(item => !entries.TryGetValue(item.Key, out string? value) || value == "unavailable")))
            || (configuration["Authentication:JwtInventory:Contract"] is { } contract && contract != JwtBearerAuthenticationContract.Fingerprint))
        {
            throw new InvalidOperationException("JWT host inventory is incomplete or does not match the shared contract.");
        }

        return entries.AsReadOnly();
    }

    [LoggerMessage(EventId = 5302, Level = LogLevel.Information,
        Message = "JWT host {Host} mode {Mode} contract v{Version} {Fingerprint} scheme/profile {SchemeProfile} profile/config {Digests}")]
    private static partial void LogContract(ILogger logger, string host, string mode, string version, string fingerprint, string schemeProfile, string digests);
}
