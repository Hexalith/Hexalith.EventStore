using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hexalith.EventStore.Admin.UI.Tests;

/// <summary>Checks that concurrent UI calls share the context's original bUnit invocation log.</summary>
public sealed class AdminUIInteropTests : AdminUITestContext
{
    /// <summary>Both invocation overloads must preserve every call and its configured response.</summary>
    [Fact]
    public async Task ConcurrentInvocationsRetainArgumentsAndConfiguredResults()
    {
        IJSRuntime runtime = Services.GetRequiredService<IJSRuntime>();
        const string identifier = "hexalithAdmin.getViewportWidth";
        const int count = 128;
        await Parallel.ForEachAsync(Enumerable.Range(0, count), TestContext.Current.CancellationToken, async (i, token) =>
        {
            try
            {
                int width = i % 2 == 0
                    ? await runtime.InvokeAsync<int>(identifier, [i])
                    : await runtime.InvokeAsync<int>(identifier, token, [i]);
                width.ShouldBe(1920);
            }
            catch (JSException exception)
            {
                throw new InvalidOperationException($"Viewport invocation {i} failed.", exception);
            }
        });

        JSInterop.Invocations.Where(call => call.Identifier == identifier)
            .Select(call => (int)call.Arguments.Single()!)
            .Order()
            .ShouldBe(Enumerable.Range(0, count));
    }
}
