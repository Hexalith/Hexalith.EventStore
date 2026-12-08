namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>Checks the invocation and broker projection of the two authoritative resiliency inputs.</summary>
internal static class CandidateInvocationResiliency
{
    private static readonly (string Field, string Name)[] _invocation =
        [("retry", "defaultRetry"), ("timeout", "daprSidecar"), ("circuitBreaker", "defaultBreaker")];

    private static readonly (string Field, string Name)[] _outbound =
        [("retry", "pubsubRetryOutbound"), ("timeout", "pubsubTimeout"), ("circuitBreaker", "pubsubBreaker")];

    private static readonly (string Field, string Name)[] _inbound =
        [("retry", "pubsubRetryInbound"), ("timeout", "subscriberTimeout")];

    /// <summary>Checks references against both sources and exact tuning against the deploy definitions only.</summary>
    internal static void Validate(CandidatePolicyYaml candidate, CandidatePolicyYaml appHost, CandidatePolicyYaml deploy)
    {
        candidate.Fields("policies", "targets");
        ValidateTargets(candidate.Field("targets"), candidateOnly: true);
        ValidateTargets(appHost.Field("targets"), candidateOnly: false);
        ValidateTargets(deploy.Field("targets"), candidateOnly: false);

        CandidatePolicyYaml policies = candidate.Field("policies");
        CandidatePolicyYaml deployPolicies = deploy.Field("policies");
        CandidatePolicyYaml appHostPolicies = appHost.Field("policies");
        policies.Fields("retries", "timeouts", "circuitBreakers");
        var references = _invocation.Concat(_outbound).Concat(_inbound);
        foreach ((string field, string group) in new[] { ("retry", "retries"), ("timeout", "timeouts"), ("circuitBreaker", "circuitBreakers") })
        {
            string[] names = [.. references.Where(reference => reference.Field == field).Select(reference => reference.Name)];
            policies.Field(group).Fields(names);
            foreach (string name in names)
            {
                CandidatePolicyYaml actual = policies.Field(group).Field(name);
                CandidatePolicyYaml expected = deployPolicies.Field(group).Field(name);
                CandidatePolicyYaml appHostDefinition = appHostPolicies.Field(group).Field(name);
                switch (group)
                {
                    case "retries":
                        RequireDefinitionFields(appHostDefinition, "policy", "maxRetries",
                            appHostDefinition.HasField("duration") ? "duration" : "maxInterval");
                        CompareDefinition(actual, expected, ["policy", "maxInterval"], ["maxRetries"]);
                        break;
                    case "circuitBreakers":
                        RequireDefinitionFields(appHostDefinition, "interval", "timeout", "trip", "maxRequests");
                        CompareDefinition(actual, expected, ["interval", "timeout", "trip"], ["maxRequests"]);
                        break;
                    default:
                        RequireDefinitionScalar(appHostDefinition);
                        actual.Expect(expected.Text());
                        break;
                }
            }
        }

        // This is a delivery safety invariant even if both source files drift together.
        foreach (CandidatePolicyYaml root in new[] { policies, appHostPolicies, deployPolicies })
        {
            root.Field("retries").Field("pubsubRetryInbound").Field("maxRetries").ExpectPlain("-1");
        }
    }

    private static void ValidateTargets(CandidatePolicyYaml targets, bool candidateOnly)
    {
        CandidatePolicyYaml apps = targets.Field("apps");
        CandidatePolicyYaml components = targets.Field("components");
        if (candidateOnly)
        {
            targets.Fields("apps", "components");
            apps.Fields("eventstore");
            components.Fields("pubsub");
        }

        ValidateBindings(apps.Field("eventstore"), _invocation);
        CandidatePolicyYaml pubsub = components.Field("pubsub");
        pubsub.Fields("outbound", "inbound");
        ValidateBindings(pubsub.Field("outbound"), _outbound);
        ValidateBindings(pubsub.Field("inbound"), _inbound);
    }

    private static void ValidateBindings(CandidatePolicyYaml target, (string Field, string Name)[] references)
    {
        target.Fields([.. references.Select(binding => binding.Field)]);
        foreach ((string field, string name) in references)
        {
            target.Field(field).Expect(name);
        }
    }

    private static void RequireDefinitionFields(CandidatePolicyYaml definition, params string[] fields)
    {
        definition.Fields(fields);
        foreach (string field in fields)
        {
            RequireDefinitionScalar(definition.Field(field));
        }
    }

    private static void RequireDefinitionScalar(CandidatePolicyYaml definition)
    {
        string value = definition.Text();
        definition.Require(value != "~" && !string.Equals(value, "null", StringComparison.OrdinalIgnoreCase),
            "expected a non-null policy value.");
    }

    private static void CompareDefinition(CandidatePolicyYaml actual, CandidatePolicyYaml expected, string[] text, string[] plain)
    {
        string[] fields = [.. text, .. plain];
        expected.Fields(fields);
        actual.Fields(fields);
        foreach (string field in text)
        {
            actual.Field(field).Expect(expected.Field(field).Text());
        }

        foreach (string field in plain)
        {
            string value = expected.Field(field).Text();
            expected.Field(field).ExpectPlain(value);
            actual.Field(field).ExpectPlain(value);
        }
    }
}
