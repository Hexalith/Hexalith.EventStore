using System.Globalization;

using Hexalith.EventStore.Aspire;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Applies the closed review delta in memory, without rendering a deployment.</summary>
internal static class AdminActivityReviewProjector
{
    /// <summary>Review comparisons cannot consume environment exceptions.</summary>
    internal const string Source = "candidate-5.18-review";

    /// <summary>Loads the review delta alongside the original candidate digests.</summary>
    internal static TopologyProjection Project(TopologyProjection baseline)
    {
        const string RelativePath = "docs/architecture/candidates/eventstore-admin-activity.yaml";
        string path = Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(), RelativePath);
        TopologyProjection review = Apply(baseline, StrictTopologyYamlLoader.LoadFile(path, Source, RelativePath));
        Dictionary<string, string> digests = new(baseline.SourceFileDigests, StringComparer.Ordinal)
        {
            [RelativePath] = StrictTopologyYamlLoader.ComputeFileSha256Hex(path),
        };
        return review with { SourceFileDigests = digests };
    }

    /// <summary>Consumes exactly the legacy Admin binding and adds transport-only ACLs.</summary>
    internal static TopologyProjection Apply(TopologyProjection baseline, YamlMappingNode root)
    {
        Keys(root, "review", "kind", "phaseB", "profile", "state", "invocation", "handoff");
        Require(root, "kind", "eventstore-admin-activity-review");
        Require(root, "phaseB", "BLOCKED_NOT_FOR_EXECUTION");
        string profile = Require(root, "profile", "InvocationOnly");
        YamlMappingNode handoff = Map(root, "handoff");
        Keys(handoff, "handoff", "driftReplay", "hostedParity");
        Require(handoff, "driftReplay", "5.8");
        Require(handoff, "hostedParity", "5.7");

        YamlMappingNode state = Map(root, "state");
        Keys(state, "state", "base", "store", "scopes", "removeConsumer", "removeBindings",
            "adminComponents", "adminStateResiliencyTargets", "adminDatabaseRoles", "adminDatabaseSecrets");
        Require(state, "base", "eventstore-postgresql-state-stores.yaml");
        string storeName = Require(state, "store", "operational-statestore");
        string admin = Require(state, "removeConsumer", "eventstore-admin");
        List(state, "scopes", "eventstore");
        List(state, "removeBindings", "AdminServer:StateStoreName", "AdminServer:EventStoreDaprHttpEndpoint");
        List(state, "adminComponents");
        List(state, "adminStateResiliencyTargets");
        List(state, "adminDatabaseRoles");
        List(state, "adminDatabaseSecrets");

        WorkloadTopologyEntry legacy = baseline.Workloads.Single(w => w.AppId == admin);
        ComponentTopologyEntry store = baseline.Components.Single(c => c.Name == storeName);
        Check("store.scopes", "eventstore,eventstore-admin", string.Join(",", store.Scopes));
        Check("admin.components", storeName, string.Join(",", legacy.ReferencedComponents));
        Check("admin.paths", "EventStore:OperationalStateStoreComponentPath", string.Join(",", legacy.ComponentPathKeys));
        Check("admin.bindings", $"AdminServer:StateStoreName={storeName}",
            string.Join(",", legacy.ReaderAndStoreBindings.Select(static p => $"{p.Key}={p.Value}")));
        Check("admin.principals", "", string.Join(",", legacy.PrincipalReferences));
        Check("admin.mounts", "", string.Join(",", legacy.MountedResourceFiles));
        Check("admin.profile", "<absent>", legacy.AdminProfile ?? "<absent>");
        Check("admin.ownerEndpoint", "False", legacy.HasOwnerEndpoint.ToString());
        Check("admin.scopes", storeName, string.Join(",", baseline.Components.Where(c => c.Scopes.Contains(admin)).Select(static c => c.Name)));
        Check("admin.rules", "", string.Join(",", baseline.AclRules.Where(r => r.CallerAppId == admin || r.ReceiverAppId == admin).Select(static r => r.RuleKey)));
        ComponentTopologyEntry broker = baseline.Components.Single(static c => c.Name == "pubsub");
        Check("delivery.defaultAction", "deny", broker.DeliveryDefaultAction);
        Check("delivery.members", "eventstore", string.Join(",", broker.Scopes));
        Check("delivery.publishers", "", string.Join(",", broker.PublishingScopes.Keys));
        Check("delivery.subscribers", "", string.Join(",", broker.SubscriptionScopes.Keys));
        Check("subscriptions", "", string.Join(",", baseline.Subscriptions.Select(static s => s.SubscriptionKey)));
        Check("resiliencyTargets",
            "app:eventstore:default,component:operational-statestore:default,component:pubsub:inbound,component:pubsub:outbound,component:statestore:default,component:tenants-statestore:default",
            string.Join(",", baseline.ResiliencyTargets.Select(static t => t.TargetKey).Order(StringComparer.Ordinal)));

        YamlMappingNode invocation = Map(root, "invocation");
        Keys(invocation, "invocation", "base", "authority", "namespace", "trustDomain", "receiver", "defaultAction",
            "caller", "callerDefaultAction", "requireAppChannel", "retries", "operations");
        Require(invocation, "base", "eventstore-invocation-delivery-policies.yaml");
        Require(invocation, "authority", "transport-only");
        string receiverId = Require(invocation, "receiver", "eventstore");
        string trust = Require(invocation, "trustDomain", "eventstore-review.invalid");
        string ns = Require(invocation, "namespace", "eventstore-review");
        string receiverDefault = Require(invocation, "defaultAction", "deny");
        string caller = Require(invocation, "caller", admin);
        string callerDefault = Require(invocation, "callerDefaultAction", "deny");
        bool channel = bool.Parse(Require(invocation, "requireAppChannel", "true"));
        int retries = int.Parse(Require(invocation, "retries", "0"), CultureInfo.InvariantCulture);
        WorkloadTopologyEntry receiver = baseline.Workloads.Single(w => w.AppId == receiverId);
        foreach (WorkloadTopologyEntry workload in baseline.Workloads)
        {
            Check($"{workload.AppId}.defaultAction", receiverDefault, workload.AclDefaultAction);
            Check($"{workload.AppId}.trustDomain", trust, workload.AclTrustDomain);
        }

        List<AclRuleTopologyEntry> rules = [.. baseline.AclRules];
        YamlSequenceNode? operations = StrictTopologyYamlLoader.GetOptionalSequence(invocation, "operations");
        Check("operations.count", "2", operations?.Children.Count.ToString(CultureInfo.InvariantCulture));
        HashSet<string> paths = new(StringComparer.Ordinal);
        foreach (YamlNode node in operations!.Children)
        {
            if (node is not YamlMappingNode op)
            {
                throw Error("operations", "mapping", node.NodeType.ToString());
            }

            string path = Scalar(op, "path");
            bool activity = path == "/internal/admin/v1/streams/activity";
            if ((!activity && path != "/internal/admin/v1/ready") || !paths.Add(path))
            {
                throw Error("operations.path", "unique activity and readiness", path);
            }

            string grant = activity ? "permission" : "operation";
            Keys(op, path, "path", "verb", "principalType", grant, "deadlineMs");
            string verb = Require(op, "verb", "GET");
            string principal = Require(op, "principalType", activity ? "human" : "workload");
            string authority = Require(op, grant, activity ? "admin:streams:activity:read" : "admin:ready");
            int deadline = int.Parse(Require(op, "deadlineMs", activity ? "2000" : "1000"), CultureInfo.InvariantCulture);
            AdminOperationPolicy policy = new(principal, activity ? authority : null, activity ? null : authority, deadline, retries, channel);
            rules.Add(new(receiverId, receiver.ReceivingSidecarConfigName!, receiverDefault, trust,
                caller, callerDefault, ns, trust, path, verb, "allow", policy));
        }

        WorkloadTopologyEntry updated = legacy with
        {
            AdminProfile = profile,
            ReferencedComponents = [],
            ComponentPathKeys = [],
            ReaderAndStoreBindings = new Dictionary<string, string>(StringComparer.Ordinal),
        };
        return baseline with
        {
            SourceName = Source,
            ProfileId = profile,
            Workloads = [.. baseline.Workloads.Select(w => w.AppId == admin ? updated : w)],
            Components = [.. baseline.Components.Select(c => c.Name == storeName ? c with { Scopes = [receiverId] } : c)],
            AclRules = [.. rules.OrderBy(static r => r.RuleKey, StringComparer.Ordinal)],
            LaneStatuses = [.. baseline.LaneStatuses, new("admin-activity-hosted", "InvocationOnly", "hosted-runtime",
                LaneVerificationState.Unproven, "No final hosted render or database readback. Phase B remains BLOCKED_NOT_FOR_EXECUTION.", "5.7")],
        };
    }

    private static void Keys(YamlMappingNode node, string field, params string[] keys)
        => Check(field, string.Join(",", keys.Order(StringComparer.Ordinal)),
            string.Join(",", node.Children.Keys.Select(static k => k.ToString()).Order(StringComparer.Ordinal)));

    private static void List(YamlMappingNode node, string field, params string[] values)
    {
        if (StrictTopologyYamlLoader.GetOptionalSequence(node, field) is null)
        {
            throw Error(field, "sequence", node[field].ToString());
        }

        IReadOnlyList<string> items = StrictTopologyYamlLoader.GetUniqueScalarList(node, field, Source, "eventstore-admin");
        if (!items.SequenceEqual(values, StringComparer.Ordinal))
        {
            throw Error(field, string.Join(",", values), node[field].ToString());
        }
    }

    private static YamlMappingNode Map(YamlMappingNode node, string key)
        => StrictTopologyYamlLoader.GetRequiredMapping(node, key, Source, "eventstore-admin");

    private static string Scalar(YamlMappingNode node, string key)
        => StrictTopologyYamlLoader.GetRequiredScalar(node, key, Source, "eventstore-admin");

    private static string Require(YamlMappingNode node, string key, string expected)
    {
        string actual = Scalar(node, key);
        Check(key, expected, actual);
        return actual;
    }

    private static void Check(string field, string expected, string? observed)
    {
        if (expected != observed)
        {
            throw Error(field, expected, observed);
        }
    }

    private static InvalidDataException Error(string field, string expected, string? observed)
        => new(new TopologyDriftFinding(Source, "eventstore-admin", field, expected, observed ?? "<missing>").ToDiagnosticString());
}
