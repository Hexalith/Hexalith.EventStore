using System.Globalization;
using System.Text.Json;

using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Shouldly;

using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

using static Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicy;
using static Hexalith.EventStore.Server.Tests.DaprComponents.DaprYamlTestHelper;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>Exercises the review-only Story 5.17 policy contract without rendering or loading Dapr resources.</summary>
public class CandidateInvocationDeliveryPolicyTests
{
    private const string CandidateFile = "eventstore-invocation-delivery-policies.yaml";
    private const string CandidateResource = "eventstore-invocation-delivery-policies";
    private const string SyntheticResource = "synthetic-kafka";
    private const string SyntheticLiveTopic = "fixture-tenant.fixture-domain.events";
    private const string SyntheticDeadLetterTopic = "deadletter." + SyntheticLiveTopic;
    private static readonly string _daprDirectory = Path.Combine(AppContext.BaseDirectory, "DaprComponents");
    private static readonly string _inputDirectory = Path.Combine(_daprDirectory, "InvocationDeliveryInputs");

    /// <summary>Checks the full declaration and its independently sourced policy inputs.</summary>
    [Fact]
    public void RepositoryDeclarationMatchesTheAcceptedPolicyInputs()
    {
        ValidateCandidate(ReadCandidate());
        ValidateManifest();
        ValidateAclSources();

        var kafka = LoadInput("Deploy", "pubsub-kafka.yaml");
        kafka.Field("metadata").Field("name").Expect(Component);
        kafka.Field("spec").Field("type").Expect("pubsub.kafka");
        kafka.Field("spec").Field("version").Expect("v1");
        new EventPublisherOptions().PubSubName.ShouldBe(Component);
        EventStoreHttpEndpointInventory.IsProbe(AppHealthPath).ShouldBeTrue();
    }

    /// <summary>Changes one tuple coordinate at a time and denies all non-exact matches.</summary>
    [Theory]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands", "POST", true)]
    [InlineData("eventstore-admin", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands", "POST", false)]
    [InlineData("eventstore", "eventstore-admin", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands", "POST", false)]
    [InlineData("eventstore", "tenants-api", "default", ReviewTrustDomain, "/api/v1/commands", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, "public", "/api/v1/commands", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands/", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/API/v1/commands", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands", "GET", false)]
    [InlineData("eventstore", "tenants", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands/bound/workload", "POST", true)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands/bound/workload", "POST", false)]
    [InlineData("eventstore", "tenants", ReviewNamespace, ReviewTrustDomain, "/api/v1/streams/read/workload", "POST", false)]
    [InlineData("tenants", "eventstore", ReviewNamespace, ReviewTrustDomain, "/process", "POST", true)]
    [InlineData("eventstore-admin", "eventstore-admin-ui", ReviewNamespace, ReviewTrustDomain, "/api/v1/commands", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/ready", "GET", true)]
    [InlineData("eventstore", "tenants", ReviewNamespace, ReviewTrustDomain, "/ready", "GET", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/ready", "POST", false)]
    [InlineData("eventstore", "tenants-api", ReviewNamespace, ReviewTrustDomain, "/alive", "GET", false)]
    [InlineData("tenants", "tenants", ReviewNamespace, ReviewTrustDomain, "/alive", "GET", true)]
    [InlineData("tenants", "eventstore", ReviewNamespace, ReviewTrustDomain, "/alive", "GET", false)]
    [InlineData("tenants", "tenants", ReviewNamespace, ReviewTrustDomain, "/alive", "POST", false)]
    [InlineData("tenants", "tenants", ReviewNamespace, ReviewTrustDomain, "/ready", "GET", false)]
    public void InvocationMatchesOnlyTheExactTuple(string receiver, string caller, string callerNamespace,
        string trustDomain, string path, string verb, bool allowed)
    {
        CandidatePolicyYaml invocation = CandidatePolicyYaml.At(ReadCandidate(), CandidateResource).Field("invocation");
        ValidateInvocation(invocation);
        MatchesInvocation(invocation, receiver, caller, callerNamespace, trustDomain, path, verb).ShouldBe(allowed);
    }

    /// <summary>Rejects exact and broad grants on each channel-only route class.</summary>
    [Theory]
    [InlineData("/domain-events")]
    [InlineData("/projections/changed")]
    [InlineData("/dapr/config")]
    [InlineData("/dapr/subscribe")]
    [InlineData("/healthz")]
    [InlineData("/actors/example/id/method/read")]
    [InlineData("/actors/**")]
    [InlineData("/dapr/*")]
    [InlineData("/projections/**")]
    [InlineData("/**")]
    public void ChannelRoutesCannotBecomeInvocationOperations(string path)
    {
        const string operation = "invocation.receivers.eventstore.callers.tenants-api.operations.0.path";
        RejectCandidateChange(operation, path, "invocation.receivers.eventstore.callers.tenants-api.operations[0].path");
    }

    /// <summary>Rejects permissive defaults, non-exact grants, health drift and wrong or open delivery scopes.</summary>
    [Theory]
    [InlineData("invocation.authority", "administrator", "invocation.authority")]
    [InlineData("invocation.receivers.eventstore.defaultAction", "allow", "invocation.receivers.eventstore.defaultAction")]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.defaultAction", "allow", "invocation.receivers.eventstore.callers.tenants-api.defaultAction")]
    [InlineData("invocation.receivers.tenants.configuration", "accesscontrol", "invocation.receivers.tenants.configuration")]
    [InlineData("invocation.receivers.eventstore-admin.callers.eventstore-admin-ui", "unresolved", "invocation.receivers.eventstore-admin.callers")]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.namespace", "default", "invocation.receivers.eventstore.callers.tenants-api.namespace")]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.trustDomain", "public", "invocation.receivers.eventstore.callers.tenants-api.trustDomain")]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.operations.0.verb", "POST,GET", "invocation.receivers.eventstore.callers.tenants-api.operations[0].verb")]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.operations.1.path", "/api/v1/commands", "invocation.receivers.eventstore.callers.tenants-api.operations[1].path")]
    [InlineData("appHealth.tenants", null, "appHealth.tenants")]
    [InlineData("appHealth.tenants.enabled", "false", "appHealth.tenants.enabled")]
    [InlineData("appHealth.eventstore-admin.path", "/ready", "appHealth.eventstore-admin.path")]
    [InlineData("appHealth.eventstore.path", "/healthz", "appHealth.eventstore.path")]
    [InlineData("appHealth.eventstore.anonymousRoutes", "/operations", "appHealth.eventstore")]
    [InlineData("appHealth.tenants-api", "true", "appHealth")]
    [InlineData("delivery.defaultAction", "allow", "delivery.defaultAction")]
    [InlineData("delivery.componentMembers.1", "sample-api", "delivery.componentMembers[1]")]
    [InlineData("delivery.componentMembers.1", "{env:SUBSCRIBER_APP_ID}", "delivery.componentMembers[1]")]
    [InlineData("delivery.topics.live.0", "acme.orders.events", "delivery.topics.live[0]")]
    [InlineData("delivery.topics.live.0", "eventstore-events", "delivery.topics.live[0]")]
    [InlineData("delivery.publishingScopes.live", null, "delivery.publishingScopes.live")]
    [InlineData("delivery.topics.producerDeadLetter.0", SyntheticDeadLetterTopic, "delivery.topics.producerDeadLetter[0]")]
    [InlineData("delivery.subscriptionScopes.live.0.app", "fixture-subscriber", "delivery.subscriptionScopes.live[0].topic")]
    public void CandidateFailsClosedOnPolicyDrift(string location, string? replacement, string diagnosticField)
        => RejectCandidateChange(location, replacement, diagnosticField);

    /// <summary>Rejects missing, swapped, orphaned and unused resilience references and unsafe retry tuning.</summary>
    [Theory]
    [InlineData("resiliency.targets.apps.eventstore", null, "resiliency.targets.apps.eventstore")]
    [InlineData("resiliency.targets.apps.eventstore.retry", null, "resiliency.targets.apps.eventstore.retry")]
    [InlineData("resiliency.targets.apps.eventstore.retry", "unbound", "resiliency.targets.apps.eventstore.retry")]
    [InlineData("resiliency.targets.apps.eventstore-admin", "orphan", "resiliency.targets.apps")]
    [InlineData("resiliency.targets.components.statestore", "obsolete", "resiliency.targets.components")]
    [InlineData("resiliency.targets.components.pubsub.inbound", null, "resiliency.targets.components.pubsub.inbound")]
    [InlineData("resiliency.targets.components.pubsub.outbound.retry", "pubsubRetryInbound", "resiliency.targets.components.pubsub.outbound.retry")]
    [InlineData("resiliency.targets.components.pubsub.inbound.timeout", "pubsubTimeout", "resiliency.targets.components.pubsub.inbound.timeout")]
    [InlineData("resiliency.targets.components.pubsub.inbound.circuitBreaker", "pubsubBreaker", "resiliency.targets.components.pubsub.inbound")]
    [InlineData("resiliency.policies.timeouts.subscriberTimeout", null, "resiliency.policies.timeouts.subscriberTimeout")]
    [InlineData("resiliency.policies.timeouts.unused", "1s", "resiliency.policies.timeouts")]
    [InlineData("resiliency.policies.retries.pubsubRetryInbound.maxRetries", "5", "resiliency.policies.retries.pubsubRetryInbound.maxRetries")]
    [InlineData("resiliency.policies.retries.pubsubRetryInbound.maxInterval", "30s", "resiliency.policies.retries.pubsubRetryInbound.maxInterval")]
    public void ResiliencyMustBindOnlyTheExactInvocationAndBrokerPolicies(string location, string? replacement, string diagnosticField)
        => RejectCandidateChange(location, replacement, diagnosticField);

    /// <summary>A correct reference name cannot stand in for an AppHost policy definition.</summary>
    [Theory]
    [InlineData("spec.policies.retries.defaultRetry", "null")]
    [InlineData("spec.policies.retries.pubsubRetryOutbound", "10s")]
    [InlineData("spec.policies.timeouts.daprSidecar", "null")]
    public void ReferencedAppHostPoliciesMustHaveDefinitions(string location, string replacement)
    {
        const string resource = "AppHost/resiliency";
        YamlNode appHost = LoadStrictYaml(Path.Combine(_inputDirectory, "AppHost", "resiliency.yaml"), resource);
        Change(appHost, location, replacement);
        var exception = Should.Throw<InvalidDataException>(() =>
            ValidateCandidate(ReadCandidate(), CandidatePolicyYaml.At(appHost, resource).Field("spec")));
        exception.Message.ShouldStartWith(resource + "." + location + ":");
    }

    /// <summary>Proves a named publisher, subscriber and callback on each independently approved topic scope.</summary>
    [Fact]
    public void SyntheticDeliveryBindsLiveAndDeadLetterRolesSeparately() => ValidateSynthetic(ReadSynthetic());

    /// <summary>Proves independently that component, app, topic and callback relationships cannot be crossed or omitted.</summary>
    [Theory]
    [InlineData("component", "another-pubsub", "component")]
    [InlineData("componentMembers.1", null, "componentMembers")]
    [InlineData("componentMembers.2", "fixture-subscriber", "componentMembers[2]")]
    [InlineData("publishingScopes.live", null, "publishingScopes.live")]
    [InlineData("publishingScopes.live.0.app", "fixture-subscriber", "publishingScopes.live[0].app")]
    [InlineData("publishingScopes.live.0.topic", "*", "publishingScopes.live[0].topic")]
    [InlineData("publishingScopes.live.0.topic", "acme.orders.events", "publishingScopes.live[0].topic")]
    [InlineData("publishingScopes.live.0.topic", "{env:LIVE_TOPIC}", "publishingScopes.live[0].topic")]
    [InlineData("publishingScopes.producerDeadLetter.0", null, "publishingScopes.producerDeadLetter")]
    [InlineData("publishingScopes.producerDeadLetter.0.topic", SyntheticLiveTopic, "publishingScopes.producerDeadLetter[0].topic")]
    [InlineData("subscriptionScopes.live.0", null, "subscriptionScopes.live")]
    [InlineData("subscriptionScopes.live.0.app", "fixture-monitor", "subscriptionScopes.live[0].app")]
    [InlineData("subscriptionScopes.producerDeadLetter", null, "subscriptionScopes.producerDeadLetter")]
    [InlineData("subscriptionScopes.producerDeadLetter.0.app", "fixture-subscriber", "subscriptionScopes.producerDeadLetter[0].app")]
    [InlineData("callbacks.live.0", null, "callbacks.live")]
    [InlineData("callbacks.live.0.app", "fixture-monitor", "callbacks.live[0].app")]
    [InlineData("callbacks.live.0.route", "/fixture-deadletter", "callbacks.live[0].route")]
    [InlineData("callbacks.live.0.topic", SyntheticDeadLetterTopic, "callbacks.live[0].topic")]
    [InlineData("callbacks.producerDeadLetter.0.route", "/fixture-delivery", "callbacks.producerDeadLetter[0].route")]
    public void SyntheticDeliveryRejectsInvalidRelationships(string location, string? replacement, string diagnosticField)
    {
        YamlNode root = ReadSynthetic();
        Change(root, location, replacement);
        var exception = Should.Throw<InvalidDataException>(() => ValidateSynthetic(root));
        exception.Message.ShouldStartWith(SyntheticResource + "." + diagnosticField + ":");
    }

    /// <summary>Rejects duplicate exact grant rows rather than deduplicating them into authorization.</summary>
    [Fact]
    public void SyntheticDeliveryRejectsDuplicateGrant()
    {
        YamlNode root = ReadSynthetic();
        var grants = (YamlSequenceNode)((YamlMappingNode)((YamlMappingNode)root).Children[new YamlScalarNode("subscriptionScopes")])
            .Children[new YamlScalarNode("live")];
        grants.Add(grants.Children[0]);
        var exception = Should.Throw<InvalidDataException>(() => ValidateSynthetic(root));
        exception.Message.ShouldStartWith(SyntheticResource + ".subscriptionScopes.live[1].topic:");
    }

    /// <summary>Reports a known resource and field without including a supplied secret-bearing scalar or key.</summary>
    [Theory]
    [InlineData("invocation.receivers.eventstore.callers.tenants-api.trustDomain", "do-not-echo-password", "invocation.receivers.eventstore.callers.tenants-api.trustDomain")]
    [InlineData("delivery.do-not-echo-password", "do-not-echo-password", "delivery")]
    public void DiagnosticDoesNotRevealUntrustedValuesOrKeys(string location, string replacement, string diagnosticField)
    {
        var exception = RejectCandidateChange(location, replacement, diagnosticField);
        exception.ToString().ShouldNotContain("do-not-echo-password");
        exception.InnerException.ShouldBeNull();
    }

    /// <summary>Rejects malformed YAML, duplicate health or resiliency keys, and multiple documents without parser text.</summary>
    [Theory]
    [InlineData("appHealth: { eventstore: {}, eventstore: do-not-echo-password }", 1)]
    [InlineData("resiliency: { targets: { apps: { eventstore: {}, eventstore: do-not-echo-password } } }", 1)]
    [InlineData("resiliency: { policies: { retries: { defaultRetry: {}, defaultRetry: do-not-echo-password } } }", 1)]
    [InlineData("invocation: [do-not-echo-password", 1)]
    [InlineData("{}\n---\ndo-not-echo-password", 2)]
    public void InvalidYamlDiagnosticIsBounded(string content, int documents)
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, content);
            var exception = Should.Throw<InvalidDataException>(() => LoadStrictYaml(file, CandidateResource));
            exception.Message.ShouldStartWith(CandidateResource + ".yaml:");
            if (documents == 1)
            {
                exception.Message.ShouldContain("invalid YAML at line");
            }
            else
            {
                exception.Message.ShouldEndWith("expected exactly one document.");
            }

            exception.ToString().ShouldNotContain("do-not-echo-password");
            exception.InnerException.ShouldBeNull();
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static YamlNode ReadCandidate() => LoadStrictYaml(Path.Combine(_inputDirectory, CandidateFile), CandidateResource);

    private static YamlNode ReadSynthetic() => LoadStrictYaml(
        Path.Combine(_daprDirectory, "Fixtures", "InvocationDelivery", "synthetic-kafka.yaml"), SyntheticResource);

    private static CandidatePolicyYaml LoadInput(string group, string file)
    {
        string resource = group + "/" + Path.GetFileNameWithoutExtension(file);
        return CandidatePolicyYaml.At(LoadStrictYaml(Path.Combine(_inputDirectory, group, file), resource), resource);
    }

    private static void ValidateCandidate(YamlNode node, CandidatePolicyYaml? appHostResiliency = null)
    {
        var candidate = CandidatePolicyYaml.At(node, CandidateResource);
        candidate.Fields("kind", "invocation", "delivery", "appHealth", "resiliency");
        candidate.Field("kind").Expect("eventstore-invocation-delivery-review");
        ValidateInvocation(candidate.Field("invocation"));
        ValidateDelivery(candidate.Field("delivery"), [], []);
        ValidateHealth(candidate.Field("appHealth"));
        CandidateInvocationResiliency.Validate(candidate.Field("resiliency"),
            appHostResiliency ?? LoadInput("AppHost", "resiliency.yaml").Field("spec"),
            LoadInput("Deploy", "resiliency.yaml").Field("spec"));
    }

    private static void ValidateSynthetic(YamlNode node) => ValidateDelivery(CandidatePolicyYaml.At(node, SyntheticResource),
        [(SyntheticLiveTopic, "fixture-subscriber", "/fixture-delivery")],
        [(SyntheticDeadLetterTopic, "fixture-monitor", "/fixture-deadletter")]);

    private static InvalidDataException RejectCandidateChange(string location, string? replacement, string diagnosticField)
    {
        YamlNode root = ReadCandidate();
        Change(root, location, replacement);
        var exception = Should.Throw<InvalidDataException>(() => ValidateCandidate(root));
        exception.Message.ShouldStartWith(CandidateResource + "." + diagnosticField + ":");
        return exception;
    }

    // Negative cases start from a fresh known-good document, with one edit per case.
    private static void Change(YamlNode root, string location, string? replacement)
    {
        ArgumentNullException.ThrowIfNull(location);
        string[] fields = location.Split('.');
        YamlNode node = root;
        foreach (string field in fields[..^1])
        {
            if (node is YamlSequenceNode list)
            {
                int index = int.Parse(field, CultureInfo.InvariantCulture);
                if (index == list.Children.Count)
                {
                    list.Add(new YamlMappingNode());
                }

                node = list.Children[index];
            }
            else
            {
                node = ((YamlMappingNode)node).Children[new YamlScalarNode(field)];
            }
        }

        string last = fields[^1];
        if (node is YamlSequenceNode sequence)
        {
            int index = int.Parse(last, CultureInfo.InvariantCulture);
            if (replacement is null)
            {
                sequence.Children.RemoveAt(index);
            }
            else if (index == sequence.Children.Count)
            {
                sequence.Add(new YamlScalarNode(replacement) { Style = ScalarStyle.Plain });
            }
            else
            {
                sequence.Children[index] = new YamlScalarNode(replacement) { Style = ScalarStyle.Plain };
            }
        }
        else
        {
            var map = (YamlMappingNode)node;
            var key = new YamlScalarNode(last);
            if (replacement is null)
            {
                _ = map.Children.Remove(key);
            }
            else
            {
                map.Children[key] = new YamlScalarNode(replacement) { Style = ScalarStyle.Plain };
            }
        }
    }

    private static void ValidateAclSources()
    {
        foreach ((_, string configuration, string file) in Receivers)
        {
            LoadInput("AppHost", file).Field("metadata").Field("name").Expect(configuration);
        }

        // Local broad policies do not confer permission. Only the exact Tenants API rows corroborate the candidate.
        CandidatePolicyYaml local = LoadInput("AppHost", "accesscontrol.yaml").Field("spec").Field("accessControl").Field("policies");
        CandidatePolicyYaml tenantApi = RequireAclCaller(local, "tenants-api");
        CandidatePolicyYaml localOperations = tenantApi.Field("operations");
        CandidatePolicyYaml[] operations = localOperations.Items();
        localOperations.Require(operations.Length == TenantApiPaths.Count, "expected the exact Tenants API operations.");
        foreach (string path in TenantApiPaths)
        {
            RequireExactAclOperation(localOperations, path, "POST");
        }

        CandidatePolicyYaml deploy = LoadInput("Deploy", "accesscontrol.yaml").Field("spec").Field("accessControl");
        CandidatePolicyYaml deployPolicies = deploy.Field("policies");
        CandidatePolicyYaml bootstrap = RequireAclCaller(deployPolicies, "tenants");
        RequireExactAclOperation(bootstrap.Field("operations"), "/api/v1/commands", "POST");
        CandidatePolicyYaml readiness = RequireAclCaller(deployPolicies, "tenants-api");
        RequireExactAclOperation(readiness.Field("operations"), "/ready", "GET");

        CandidatePolicyYaml admin = LoadInput("Deploy", "accesscontrol.eventstore-admin.yaml").Field("spec").Field("accessControl");
        admin.Field("defaultAction").Expect("deny");
        var adminPolicies = admin.Field("policies");
        adminPolicies.Require(adminPolicies.Items().Length == 0, "Admin Server has no approved inbound peers.");
    }

    private static CandidatePolicyYaml RequireAclCaller(CandidatePolicyYaml policies, string appId)
    {
        CandidatePolicyYaml[] matches = policies.Items().Where(policy => policy.Field("appId").Text() == appId).ToArray();
        policies.Require(matches.Length == 1, "expected exactly one corroborating caller.");
        return matches[0];
    }

    private static void RequireExactAclOperation(CandidatePolicyYaml operations, string path, string expectedVerb)
    {
        CandidatePolicyYaml[] matches = operations.Items().Where(item => item.Field("name").Text() == path).ToArray();
        operations.Require(matches.Length == 1, "expected exactly one corroborating operation.");
        matches[0].Field("action").Expect("allow");
        CandidatePolicyYaml verbs = matches[0].Field("httpVerb");
        CandidatePolicyYaml[] verb = verbs.Items();
        verbs.Require(verb.Length == 1, "expected exactly one corroborating verb.");
        verb[0].Expect(expectedVerb);
    }

    private static void ValidateManifest()
    {
        string field = "modules";
        try
        {
            using FileStream stream = File.OpenRead(Path.Combine(_inputDirectory, "hexalith.module-manifest.v2.json"));
            using JsonDocument manifest = JsonDocument.Parse(stream);
            JsonElement module = manifest.RootElement.GetProperty("modules").EnumerateArray()
                .Single(module => module.GetProperty("identity").GetProperty("moduleId").GetString() == Publisher);
            field = "identity.servers";
            JsonElement gateway = module.GetProperty("identity").GetProperty("servers").EnumerateArray()
                .Single(server => server.GetProperty("id").GetString() == "gateway");
            RequireManifest(gateway.GetProperty("appId").GetString() == Publisher, field);

            field = "runtime.dapr";
            _ = module.GetProperty("runtime").GetProperty("dapr").EnumerateArray()
                .Single(binding => binding.GetProperty("role").GetString() == "events"
                    && binding.GetProperty("capability").GetString() == Component
                    && binding.GetProperty("configurationKey").GetString() == "EventStore:Publisher:PubSubName"
                    && binding.GetProperty("servers").EnumerateArray().Select(server => server.GetString()).SequenceEqual(["gateway"]));

            field = "surfaces.interfaces.invocationRules";
            JsonElement[] rules = [.. module.GetProperty("surfaces").GetProperty("interfaces").EnumerateArray()
                .Single(surface => surface.GetProperty("name").GetString() == "eventstore-gateway"
                    && surface.GetProperty("server").GetString() == "gateway")
                .GetProperty("invocationRules").EnumerateArray()];
            JsonElement[] api = [.. rules.Where(rule => rule.GetProperty("caller").GetString() == "tenants-api")];
            RequireManifest(api.Length == TenantApiPaths.Count, field);
            foreach (string path in TenantApiPaths)
            {
                RequireManifest(api.Count(rule => IsManifestPost(rule, path)) == 1, field);
            }

            RequireManifest(rules.Count(rule => rule.GetProperty("caller").GetString() == "tenants"
                && IsManifestPost(rule, "/api/v1/commands/bound/workload")) == 1, field);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidDataException("hexalith.module-manifest.v2.json." + field + ": invalid comparison input.");
        }
    }

    private static bool IsManifestPost(JsonElement rule, string path)
        => rule.GetProperty("path").GetString() == path
            && rule.GetProperty("verbs").EnumerateArray().Select(verb => verb.GetString()).SequenceEqual(["POST"]);

    private static void RequireManifest(bool condition, string field)
    {
        if (!condition)
        {
            throw new InvalidDataException("hexalith.module-manifest.v2.json." + field + ": does not match the approved contract.");
        }
    }
}
