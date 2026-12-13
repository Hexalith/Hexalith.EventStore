namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Minimal <see cref="DelegatingHandler"/> wrapper used to verify nested redirecting handler detection.</summary>
/// <param name="innerHandler">The inner transport handler.</param>
internal sealed class RedirectWrappingDelegatingHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler);
