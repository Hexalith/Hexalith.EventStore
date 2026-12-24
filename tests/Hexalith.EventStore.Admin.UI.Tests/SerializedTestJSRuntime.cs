using Microsoft.JSInterop;

namespace Hexalith.EventStore.Admin.UI.Tests;

/// <summary>
/// Protects bUnit's invocation dictionary when Fluent UI render callbacks overlap.
/// Only registration is synchronous. Pending mock results can complete independently.
/// </summary>
/// <param name="runtime">The current test context's configured bUnit runtime.</param>
internal sealed class SerializedTestJSRuntime(IJSRuntime runtime) : IJSRuntime
{
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        try
        {
            lock (_gate)
            {
                return runtime.InvokeAsync<TValue>(identifier, args);
            }
        }
        catch (JSException exception)
        {
            return ValueTask.FromException<TValue>(exception);
        }
    }

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        try
        {
            lock (_gate)
            {
                return runtime.InvokeAsync<TValue>(identifier, cancellationToken, args);
            }
        }
        catch (JSException exception)
        {
            return ValueTask.FromException<TValue>(exception);
        }
    }
}
