using Hexalith.EventStore.DomainService;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>Validates the review-only contract against the accepted route and workload inventory.</summary>
internal static class CandidateInvocationDeliveryPolicy
{
    /// <summary>The namespace used only to compare exact invocation tuples.</summary>
    internal const string ReviewNamespace = "eventstore-review";

    /// <summary>The non-hosted trust domain used only for review.</summary>
    internal const string ReviewTrustDomain = "eventstore-review.invalid";

    /// <summary>The exact path bound to the existing sidecar app-health checks.</summary>
    internal const string AppHealthPath = "/alive";

    /// <summary>The only EventStore producer app identity in the candidate.</summary>
    internal const string Publisher = "eventstore";

    /// <summary>The logical Kafka component name bound by the EventStore gateway.</summary>
    internal const string Component = "pubsub";

    // Workload and ACL bindings from Story 5.6's AppHostSidecarArgumentParityTests.
    private static readonly (string App, string Config, string File)[] _receivers =
    [
        (Publisher, "accesscontrol", "accesscontrol.yaml"),
        ("eventstore-admin", "accesscontrol-eventstore-admin", "accesscontrol.eventstore-admin.yaml"),
        ("tenants", "accesscontrol-tenants", "accesscontrol.tenants.yaml"),
    ];

    private static readonly string[] _tenantApiPaths = ["/api/v1/commands", "/api/v1/queries"];
    private static readonly string[] _bootstrapPaths = ["/api/v1/commands", "/api/v1/commands/bound/workload"];
    // Only the exact command, query, replay, projection and metadata callers corroborated for the Tenants host.
    private static readonly string[] _domainPaths = ["/process", "/query", "/replay-state", "/project", "/admin/operational-index-metadata"];

    /// <summary>Gets the independently recorded workload-to-ACL bindings.</summary>
    internal static IReadOnlyList<(string App, string Config, string File)> Receivers => _receivers;

    /// <summary>Gets the Tenants API POST paths corroborated by the manifest and local ACL.</summary>
    internal static IReadOnlyList<string> TenantApiPaths => _tenantApiPaths;

    /// <summary>Checks logical receivers, exact operations, and channel-only separation.</summary>
    internal static void ValidateInvocation(CandidatePolicyYaml invocation)
    {
        invocation.Fields("authority", "namespace", "trustDomain", "receivers", "channelOnly");
        invocation.Field("authority").Expect("transport-only");
        invocation.Field("namespace").Expect(ReviewNamespace);
        invocation.Field("trustDomain").Expect(ReviewTrustDomain);

        CandidatePolicyYaml receivers = invocation.Field("receivers");
        receivers.Fields([.. _receivers.Select(binding => binding.App)]);
        foreach ((string app, string configuration, _) in _receivers)
        {
            CandidatePolicyYaml receiver = receivers.Field(app);
            receiver.Fields("configuration", "defaultAction", "callers");
            receiver.Field("configuration").Expect(configuration);
            receiver.Field("defaultAction").Expect("deny");
            CandidatePolicyYaml callers = receiver.Field("callers");
            switch (app)
            {
                case Publisher:
                    callers.Fields("tenants-api", "tenants");
                    ValidateCaller(callers.Field("tenants-api"), _tenantApiPaths, probe: "/ready");
                    ValidateCaller(callers.Field("tenants"), _bootstrapPaths);
                    break;
                case "tenants":
                    callers.Fields(Publisher, "tenants");
                    ValidateCaller(callers.Field(Publisher), _domainPaths);
                    ValidateCaller(callers.Field("tenants"), [], probe: "/alive");
                    foreach (string route in _domainPaths)
                    {
                        receiver.Require(EventStoreDomainServiceRoutes.TryGet(route, out var protectedRoute)
                            && protectedRoute.Route == route, "approved domain-service route is no longer in the SDK catalog.");
                    }

                    break;
                default:
                    callers.Fields();
                    break;
            }
        }

        CandidatePolicyYaml channel = invocation.Field("channelOnly");
        channel.Fields("subscriptionCallbacks", "subscriptionDiscovery", "frameworkConfiguration", "frameworkHealth", "actorRoutePrefix");
        ExactScalars(channel.Field("subscriptionCallbacks"), ["/domain-events", "/projections/changed"]);
        channel.Field("subscriptionDiscovery").Expect("/dapr/subscribe");
        channel.Field("frameworkConfiguration").Expect("/dapr/config");
        channel.Field("frameworkHealth").Expect("/healthz");
        channel.Field("actorRoutePrefix").Expect("/actors/");
    }

    /// <summary>Evaluates an exact tuple in a previously validated invocation contract. A match is transport-only.</summary>
    internal static bool MatchesInvocation(CandidatePolicyYaml invocation, string receiver, string caller,
        string callerNamespace, string trustDomain, string path, string verb)
    {
        if (callerNamespace != ReviewNamespace || trustDomain != ReviewTrustDomain)
        {
            return false;
        }

        var policies = invocation.Field("receivers");
        if (!policies.HasField(receiver) || !policies.Field(receiver).Field("callers").HasField(caller))
        {
            return false;
        }

        var policy = policies.Field(receiver).Field("callers").Field(caller);
        return policy.Field("namespace").Text() == callerNamespace
            && policy.Field("trustDomain").Text() == trustDomain
            && policy.Field("operations").Items().Any(operation => operation.Field("path").Text() == path
                && operation.Field("verb").Text() == verb);
    }

    /// <summary>Requires health probes on exactly the accepted sidecars. It declares no application routes.</summary>
    internal static void ValidateHealth(CandidatePolicyYaml health)
    {
        health.Fields([.. _receivers.Select(binding => binding.App)]);
        foreach ((string app, _, _) in _receivers)
        {
            CandidatePolicyYaml probe = health.Field(app);
            probe.Fields("enabled", "path");
            probe.Field("enabled").ExpectPlain("true");
            probe.Field("path").Expect(AppHealthPath);
        }
    }

    /// <summary>Checks a candidate or synthetic Kafka contract against only its separately approved delivery tuples.</summary>
    internal static void ValidateDelivery(CandidatePolicyYaml delivery,
        (string Topic, string Subscriber, string Route)[] live, (string Topic, string Subscriber, string Route)[] deadLetter)
    {
        delivery.Fields("component", "type", "version", "defaultAction", "producerRole", "componentMembers",
            "topics", "publishingScopes", "subscriptionScopes", "callbacks");
        delivery.Field("component").Expect(Component);
        delivery.Field("type").Expect("pubsub.kafka");
        delivery.Field("version").Expect("v1");
        delivery.Field("defaultAction").Expect("deny");
        delivery.Field("producerRole").Expect(Publisher);
        ExactScalars(delivery.Field("componentMembers"),
            [.. live.Concat(deadLetter).Select(grant => grant.Subscriber).Append(Publisher).Distinct(StringComparer.Ordinal)]);

        foreach (string field in new[] { "topics", "publishingScopes", "subscriptionScopes", "callbacks" })
        {
            delivery.Field(field).Fields("live", "producerDeadLetter");
        }

        ValidateDeliveryScope(delivery, "live", live);
        ValidateDeliveryScope(delivery, "producerDeadLetter", deadLetter);
    }

    private static void ValidateCaller(CandidatePolicyYaml caller, string[] paths, string? probe = null)
    {
        caller.Fields("defaultAction", "namespace", "trustDomain", "operations");
        caller.Field("defaultAction").Expect("deny");
        caller.Field("namespace").Expect(ReviewNamespace);
        caller.Field("trustDomain").Expect(ReviewTrustDomain);

        CandidatePolicyYaml operations = caller.Field("operations");
        var remaining = new HashSet<string>(paths, StringComparer.Ordinal);
        if (probe is not null)
        {
            _ = remaining.Add(probe);
        }

        foreach (CandidatePolicyYaml operation in operations.Items())
        {
            operation.Fields("path", "verb");
            var path = operation.Field("path");
            string value = path.Text();
            path.Require(remaining.Remove(value), "unapproved or duplicate invocation path.");
            operation.Field("verb").Expect(value == probe ? "GET" : "POST");
        }

        operations.Require(remaining.Count == 0, "missing approved invocation operation.");
    }

    private static void ValidateDeliveryScope(CandidatePolicyYaml delivery, string scope,
        (string Topic, string Subscriber, string Route)[] approved)
    {
        ExactScalars(delivery.Field("topics").Field(scope), [.. approved.Select(grant => grant.Topic)]);
        ExactDeliveryRows(delivery.Field("publishingScopes").Field(scope),
            [.. approved.Select(grant => (grant.Topic, Publisher, (string?)null))], hasRoute: false);
        ExactDeliveryRows(delivery.Field("subscriptionScopes").Field(scope),
            [.. approved.Select(grant => (grant.Topic, grant.Subscriber, (string?)null))], hasRoute: false);
        ExactDeliveryRows(delivery.Field("callbacks").Field(scope),
            [.. approved.Select(grant => (grant.Topic, grant.Subscriber, (string?)grant.Route))], hasRoute: true);
    }

    private static void ExactDeliveryRows(CandidatePolicyYaml scope, (string Topic, string App, string? Route)[] approved, bool hasRoute)
    {
        var remaining = approved.ToDictionary(grant => grant.Topic, StringComparer.Ordinal);
        foreach (CandidatePolicyYaml grant in scope.Items())
        {
            grant.Fields(hasRoute ? ["app", "topic", "route"] : ["app", "topic"]);
            CandidatePolicyYaml topic = grant.Field("topic");
            topic.Require(remaining.Remove(topic.Text(), out var expected), "unapproved or duplicate topic in this scope.");
            grant.Field("app").Expect(expected.App);
            if (hasRoute)
            {
                grant.Field("route").Expect(expected.Route!);
            }
        }

        scope.Require(remaining.Count == 0, "missing approved delivery grant.");
    }

    private static void ExactScalars(CandidatePolicyYaml sequence, string[] expected)
    {
        var remaining = new HashSet<string>(expected, StringComparer.Ordinal);
        foreach (CandidatePolicyYaml item in sequence.Items())
        {
            item.Require(remaining.Remove(item.Text()), "unapproved or duplicate value.");
        }

        sequence.Require(remaining.Count == 0, "missing approved value.");
    }
}
