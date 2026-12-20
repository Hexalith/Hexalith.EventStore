using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.FrontComposer.Contracts.Rendering;

using Microsoft.AspNetCore.Components.Authorization;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// Bridges <see cref="AuthenticationStateProvider"/> to FrontComposer's <see cref="IUserContextAccessor"/>
/// so the shell fails closed when unauthenticated and isolates per-circuit UI storage scope when authenticated.
/// </summary>
public sealed class AdminShellUserContextAccessor : IUserContextAccessor, IDisposable {
    private const string GlobalAdminShellScope = "eventstore-admin";
    private const string FallbackAuthenticatedUser = "eventstore-admin-operator";

    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly Lock _sync = new();
    private Task<AuthenticationState>? _pendingAuthTask;
    private ClaimsPrincipal? _cachedPrincipal;
    private bool _hasCachedPrincipal;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminShellUserContextAccessor"/> class.
    /// </summary>
    /// <param name="authenticationStateProvider">The active Blazor authentication state provider.</param>
    public AdminShellUserContextAccessor(AuthenticationStateProvider authenticationStateProvider) {
        ArgumentNullException.ThrowIfNull(authenticationStateProvider);
        _authenticationStateProvider = authenticationStateProvider;
        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    /// <inheritdoc />
    public string? TenantId => ExtractTenantScope(ResolveCurrentPrincipal());

    /// <inheritdoc />
    public string? UserId => ExtractUserId(ResolveCurrentPrincipal());

    /// <summary>
    /// Refreshes the cached principal asynchronously from <see cref="AuthenticationStateProvider"/>.
    /// </summary>
    /// <returns>The resolved <see cref="ClaimsPrincipal"/>, or an anonymous principal on failure.</returns>
    public async Task<ClaimsPrincipal> RefreshAsync() {
        Task<AuthenticationState> task;
        try {
            task = _authenticationStateProvider.GetAuthenticationStateAsync();
        }
        catch (Exception) {
            ClaimsPrincipal anonymous = new(new ClaimsIdentity());
            SetCachedPrincipal(anonymous, expectedPending: null);
            return anonymous;
        }

        lock (_sync) {
            if (_disposed) {
                return new ClaimsPrincipal(new ClaimsIdentity());
            }

            _pendingAuthTask = task;
        }

        try {
            AuthenticationState state = await task.ConfigureAwait(false);
            SetCachedPrincipal(state.User, expectedPending: task);
            return state.User;
        }
        catch (Exception) {
            ClaimsPrincipal anonymous = new(new ClaimsIdentity());
            SetCachedPrincipal(anonymous, expectedPending: task);
            return anonymous;
        }
    }

    /// <inheritdoc />
    public void Dispose() {
        lock (_sync) {
            if (_disposed) {
                return;
            }

            _disposed = true;
            _pendingAuthTask = null;
            _cachedPrincipal = null;
            _hasCachedPrincipal = false;
        }

        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
    }

    private ClaimsPrincipal? ResolveCurrentPrincipal() {
        Task<AuthenticationState>? pendingToInspect;
        lock (_sync) {
            if (_disposed) {
                return null;
            }

            pendingToInspect = _pendingAuthTask;
            if (pendingToInspect is null && _hasCachedPrincipal) {
                return _cachedPrincipal;
            }
        }

        if (pendingToInspect is not null) {
            return TryConsumeTask(pendingToInspect);
        }

        Task<AuthenticationState> task;
        try {
            task = _authenticationStateProvider.GetAuthenticationStateAsync();
        }
        catch (Exception) {
            return null;
        }

        if (task.IsCompletedSuccessfully) {
            ClaimsPrincipal user = task.Result.User;
            SetCachedPrincipal(user, expectedPending: null);
            return user;
        }

        lock (_sync) {
            if (_disposed) {
                return null;
            }

            _pendingAuthTask = task;
        }

        _ = ObserveTransitionAsync(task);
        return TryConsumeTask(task);
    }

    private ClaimsPrincipal? TryConsumeTask(Task<AuthenticationState> task) {
        if (task.IsCompletedSuccessfully) {
            ClaimsPrincipal user = task.Result.User;
            SetCachedPrincipal(user, expectedPending: task);
            return user;
        }

        if (task.IsFaulted || task.IsCanceled) {
            SetCachedPrincipal(null, expectedPending: task);
            return null;
        }

        return null;
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> task) {
        lock (_sync) {
            if (_disposed) {
                return;
            }

            // Store the latest in-flight task so concurrent ScopeBoundaryService readers can
            // synchronously read task.Result.User as soon as the task completes without racing
            // our async continuation.
            _pendingAuthTask = task;
            _cachedPrincipal = null;
            _hasCachedPrincipal = false;
        }

        if (task.IsCompleted) {
            _ = TryConsumeTask(task);
            return;
        }

        _ = ObserveTransitionAsync(task);
    }

    private async Task ObserveTransitionAsync(Task<AuthenticationState> task) {
        try {
            AuthenticationState state = await task.ConfigureAwait(false);
            SetCachedPrincipal(state.User, expectedPending: task);
        }
        catch (Exception) {
            SetCachedPrincipal(null, expectedPending: task);
        }
    }

    private void SetCachedPrincipal(ClaimsPrincipal? principal, Task<AuthenticationState>? expectedPending) {
        lock (_sync) {
            if (_disposed) {
                return;
            }

            if (expectedPending is not null && !ReferenceEquals(_pendingAuthTask, expectedPending)) {
                return;
            }

            _pendingAuthTask = null;
            _cachedPrincipal = principal;
            _hasCachedPrincipal = true;
        }
    }

    private static string? ExtractUserId(ClaimsPrincipal? principal) {
        if (principal?.Identity?.IsAuthenticated != true) {
            return null;
        }

        string? subject = principal.FindFirst("sub")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst(ClaimTypes.Name)?.Value
            ?? principal.Identity.Name;

        if (!string.IsNullOrWhiteSpace(subject)
            && !subject.Contains(':', StringComparison.Ordinal)
            && !IsSyntheticIdentifier(subject)) {
            return subject.Trim();
        }

        // Test and local authenticated principals with explicit AdminRole claims still require a
        // non-synthetic circuit storage identifier while remaining strictly authenticated.
        return HasRecognizedAdminClaim(principal) ? FallbackAuthenticatedUser : null;
    }

    private static string? ExtractTenantScope(ClaimsPrincipal? principal) {
        if (principal?.Identity?.IsAuthenticated != true) {
            return null;
        }

        string? currentTenant = principal.FindFirst("eventstore:current-tenant")?.Value;
        if (TenantCanonicalizer.TryCanonicalize(currentTenant, out string canonicalCurrent)
            && !IsSyntheticIdentifier(canonicalCurrent)) {
            return canonicalCurrent;
        }

        foreach (Claim claim in principal.FindAll("eventstore:tenant")) {
            if (TenantCanonicalizer.TryCanonicalize(claim.Value, out string canonicalTenant)
                && !IsSyntheticIdentifier(canonicalTenant)) {
                return canonicalTenant;
            }
        }

        foreach (Claim claim in principal.FindAll("tenants")) {
            if (TryExtractFirstTenantFromClaim(claim.Value, out string canonicalTenant)
                && !IsSyntheticIdentifier(canonicalTenant)) {
                return canonicalTenant;
            }
        }

        return HasRecognizedAdminClaim(principal) ? GlobalAdminShellScope : null;
    }

    private static bool TryExtractFirstTenantFromClaim(string? claimValue, out string canonicalTenant) {
        canonicalTenant = string.Empty;
        if (string.IsNullOrWhiteSpace(claimValue)) {
            return false;
        }

        if (claimValue.StartsWith('[')) {
            try {
                string[]? tenants = JsonSerializer.Deserialize<string[]>(claimValue);
                if (tenants is not null) {
                    foreach (string tenant in tenants) {
                        if (TenantCanonicalizer.TryCanonicalize(tenant, out canonicalTenant)) {
                            return true;
                        }
                    }
                }
            }
            catch (JsonException) {
                return false;
            }

            return false;
        }

        return TenantCanonicalizer.TryCanonicalize(claimValue, out canonicalTenant);
    }

    private static bool HasRecognizedAdminClaim(ClaimsPrincipal principal)
        => principal.HasClaim(static c =>
            c.Type == AdminClaimTypes.Role
            || c.Type is "global_admin" or "is_global_admin" or "eventstore:permission"
            || c.Type == ClaimTypes.Role
            || c.Type == "role"
            || c.Type == "roles");

    private static bool IsSyntheticIdentifier(string value)
        => string.Equals(value, "default", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "anonymous", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "demo", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "test", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "counter", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "counter-demo", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "synthetic", StringComparison.OrdinalIgnoreCase);
}
