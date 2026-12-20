namespace Hexalith.EventStore.Contracts.Routing;

/// <summary>Marks an SDK-owned technical HTTP action that unconditionally returns typed HTTP 501 ProblemDetails while deferred.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class EventStoreDeferredHttpActionAttribute : Attribute;
