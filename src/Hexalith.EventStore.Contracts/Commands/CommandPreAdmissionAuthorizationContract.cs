namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>
/// Wire contract constants for pre-admission domain command authorization between the EventStore gateway
/// and domain services.
/// </summary>
public static class CommandPreAdmissionAuthorizationContract
{
    /// <summary>
    /// The canonical domain-service HTTP route invoked before durable idempotency admission.
    /// </summary>
    public const string Route = "/process/authorize";

    /// <summary>
    /// The Dapr service-invocation method name corresponding to <see cref="Route"/>.
    /// </summary>
    public const string MethodName = "process/authorize";

    /// <summary>
    /// The response header required on a successful pre-admission authorization response.
    /// </summary>
    public const string DecisionHeaderName = "X-Hexalith-Authorization-Decision";

    /// <summary>
    /// The exact value of <see cref="DecisionHeaderName"/> indicating authorization succeeded.
    /// </summary>
    public const string AllowedDecisionValue = "allowed-v1";

    /// <summary>
    /// The response header carrying a closed safe-denial marker when authorization fails.
    /// </summary>
    public const string DenialHeaderName = "X-Hexalith-Authorization-Denial";

    /// <summary>
    /// The exact value of <see cref="DenialHeaderName"/> for a recognized metadata-only safe denial.
    /// </summary>
    public const string DenialHeaderValue = "v1";
}
