using System.Security.Claims;

using Microsoft.AspNetCore.Components.Authorization;

namespace Hexalith.EventStore.Admin.UI.Tests.Layout;

/// <summary>
/// Controllable <see cref="AuthenticationStateProvider"/> for testing asynchronous
/// authentication state transitions.
/// </summary>
internal sealed class TestTransitionAuthStateProvider(ClaimsPrincipal initialPrincipal) : AuthenticationStateProvider {
    private Task<AuthenticationState> _current = Task.FromResult(new AuthenticationState(initialPrincipal));

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => _current;

    public void PublishTransition(Task<AuthenticationState> nextStateTask) {
        _current = nextStateTask;
        NotifyAuthenticationStateChanged(nextStateTask);
    }
}
