namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a single normalized Dapr service-invocation access control operation tuple.
/// </summary>
/// <param name="ReceiverAppId">The receiving workload's Dapr app ID.</param>
/// <param name="ConfigurationName">The Dapr Configuration <c>metadata.name</c> owning this rule.</param>
/// <param name="ReceiverDefaultAction">The receiver-level <c>spec.accessControl.defaultAction</c>.</param>
/// <param name="ReceiverTrustDomain">The receiver-level <c>spec.accessControl.trustDomain</c>.</param>
/// <param name="CallerAppId">The caller workload's Dapr app ID.</param>
/// <param name="CallerDefaultAction">The caller-policy-level <c>defaultAction</c>.</param>
/// <param name="CallerNamespace">The caller workload's namespace.</param>
/// <param name="CallerTrustDomain">The caller workload's trust domain.</param>
/// <param name="OperationPath">The exact operation route path.</param>
/// <param name="HttpVerb">The single normalized HTTP verb (for example <c>POST</c>, <c>GET</c>).</param>
/// <param name="Action">The operation action (for example <c>allow</c>, <c>deny</c>).</param>
/// <param name="AdminPolicy">Application authority and budget for an invocation-only Admin operation.</param>
public sealed record AclRuleTopologyEntry(
    string ReceiverAppId,
    string ConfigurationName,
    string ReceiverDefaultAction,
    string ReceiverTrustDomain,
    string CallerAppId,
    string CallerDefaultAction,
    string CallerNamespace,
    string CallerTrustDomain,
    string OperationPath,
    string HttpVerb,
    string Action,
    AdminOperationPolicy? AdminPolicy = null)
{
    /// <summary>
    /// Gets the canonical composite identity key for exact rule matching and diagnostics.
    /// </summary>
    public string RuleKey => $"{ReceiverAppId}<-{CallerAppId}:{HttpVerb}:{OperationPath}";
}
