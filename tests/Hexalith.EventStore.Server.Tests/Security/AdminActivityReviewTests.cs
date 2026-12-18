using Shouldly;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>Checks the entire proposed delta, including absence of extra callers, bindings or grants.</summary>
public sealed class AdminActivityReviewTests
{
    private static readonly string Candidate = File.ReadAllText(Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "../../../../../docs/architecture/candidates/eventstore-admin-activity.yaml")));

    [Fact]
    public void MatchesOnlyDeclaredRemovalAndTwoOperations() => IsAdmissible(Candidate).ShouldBeTrue();

    [Theory]
    [InlineData("defaultAction: deny", "defaultAction: allow")]
    [InlineData("callerDefaultAction: deny", "callerDefaultAction: allow")]
    [InlineData("caller: eventstore-admin", "caller: other")]
    [InlineData("receiver: eventstore", "receiver: eventstore-admin")]
    [InlineData("namespace: eventstore-review", "namespace: other")]
    [InlineData("eventstore-review.invalid", "other.invalid")]
    [InlineData("requireAppChannel: true", "requireAppChannel: false")]
    [InlineData("verb: GET", "verb: POST")]
    [InlineData("/internal/admin/v1/streams/activity", "/internal/admin/v1/*")]
    [InlineData("/internal/admin/v1/ready", "/ready")]
    [InlineData("principalType: human", "principalType: workload")]
    [InlineData("operations:", "operations:\n    - { path: /actors, verb: GET }")]
    [InlineData("scopes: [eventstore]", "scopes: [eventstore, eventstore-admin]")]
    [InlineData("adminComponents: []", "adminComponents: [statestore]")]
    [InlineData("adminDatabaseRoles: []", "adminDatabaseRoles: [reader]")]
    [InlineData("adminStateResiliencyTargets: []", "adminStateResiliencyTargets: [operational-statestore]")]
    public void RejectsExpandedAuthority(string original, string replacement)
        => IsAdmissible(Candidate.Replace(original, replacement, StringComparison.Ordinal)).ShouldBeFalse();

    private static bool IsAdmissible(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root
            || root.Children.Count != 6 || root["kind"].ToString() != "eventstore-admin-activity-review"
            || root["phaseB"].ToString() != "BLOCKED_NOT_FOR_EXECUTION" || root["profile"].ToString() != "InvocationOnly")
        {
            return false;
        }

        return root["state"].Equals(YamlNodeFrom("""
            base: eventstore-postgresql-state-stores.yaml
            store: operational-statestore
            scopes: [eventstore]
            removeConsumer: eventstore-admin
            removeBindings: [AdminServer:StateStoreName, AdminServer:EventStoreDaprHttpEndpoint]
            adminComponents: []
            adminStateResiliencyTargets: []
            adminDatabaseRoles: []
            adminDatabaseSecrets: []
            """))
            && root["invocation"].Equals(YamlNodeFrom("""
            base: eventstore-invocation-delivery-policies.yaml
            authority: transport-only
            namespace: eventstore-review
            trustDomain: eventstore-review.invalid
            receiver: eventstore
            defaultAction: deny
            caller: eventstore-admin
            callerDefaultAction: deny
            requireAppChannel: true
            retries: 0
            operations:
              - { path: /internal/admin/v1/streams/activity, verb: GET, principalType: human, permission: "admin:streams:activity:read", deadlineMs: 2000 }
              - { path: /internal/admin/v1/ready, verb: GET, principalType: workload, operation: "admin:ready", deadlineMs: 1000 }
            """))
            && root["handoff"].Equals(YamlNodeFrom("""{driftReplay: "5.8", hostedParity: "5.7"}"""));
    }

    private static YamlNode YamlNodeFrom(string input)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(input));
        return stream.Documents.Single().RootNode;
    }
}
