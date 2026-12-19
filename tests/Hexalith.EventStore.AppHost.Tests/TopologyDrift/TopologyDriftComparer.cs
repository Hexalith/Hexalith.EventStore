using System.Globalization;
using System.Text.RegularExpressions;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Deterministically compares canonical <see cref="TopologyProjection"/> instances across all
/// Story 5.8 typed fields, enforces structural invariants (duplicate, placeholder, default-open,
/// unbound, and case-mismatched identities), and validates bounded exceptions while rejecting
/// ignored fields and production-grant widening.
/// </summary>
internal static partial class TopologyDriftComparer
{
    private static readonly HashSet<string> NonProductionBoundedSources = new(StringComparer.OrdinalIgnoreCase)
    {
        AppHostTopologyProjector.RunModeSourceName,
        DeployTemplateVariantProjector.PrimaryDeploySourceName,
        PlatformDescriptorTopologyProjector.PlatformSourceName,
    };

    private static readonly HashSet<BoundedTopologyException> CataloguedIdentityTranslations =
    [
        .. ApprovedTopologyExceptionCatalog.GetAppHostRunVsCandidateExceptions(),
        .. ApprovedTopologyExceptionCatalog.GetAppHostPublishVsCandidateExceptions(),
        .. ApprovedTopologyExceptionCatalog.GetLegacyDeployTemplatesVsCandidateExceptions(),
    ];

    private static readonly HashSet<string> AllowedAngleBracketSentinels = new(StringComparer.OrdinalIgnoreCase)
    {
        "<null>",
        "<missing>",
        "<absent>",
    };
    private static readonly HashSet<string> ForbiddenWildcardTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "*",
        "**",
        "ANY",
        "IGNORE",
        "SKIP",
        "ALL",
    };

    /// <summary>
    /// Validates a list of <see cref="BoundedTopologyException"/> entries, rejecting missing metadata,
    /// wildcards/ignored-field markers, and any production-grant widening exception.
    /// </summary>
    /// <param name="exceptions">The candidate bounded exceptions to validate.</param>
    /// <returns>Unapproved policy findings for any rejected exception; empty when all exceptions are valid.</returns>
    public static IReadOnlyList<TopologyDriftFinding> ValidateExceptions(
        IReadOnlyList<BoundedTopologyException> exceptions)
    {
        ArgumentNullException.ThrowIfNull(exceptions);
        List<TopologyDriftFinding> violations = [];
        HashSet<string> seenIds = new(StringComparer.Ordinal);

        foreach (BoundedTopologyException ex in exceptions)
        {
            string resource = string.IsNullOrWhiteSpace(ex.ExceptionId) ? "<unnamed-exception>" : ex.ExceptionId;

            if (string.IsNullOrWhiteSpace(ex.ExceptionId))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "exceptionId", "non-empty", "<empty>"));
            }
            else if (!seenIds.Add(ex.ExceptionId))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "exceptionId", "unique", $"duplicate:{ex.ExceptionId}"));
            }

            if (string.IsNullOrWhiteSpace(ex.Owner))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "owner", "non-empty", "<empty>"));
            }

            if (string.IsNullOrWhiteSpace(ex.Rationale))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "rationale", "non-empty", "<empty>"));
            }

            if (string.IsNullOrWhiteSpace(ex.Source))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "source", "non-empty", "<empty>"));
            }

            if (string.IsNullOrWhiteSpace(ex.Resource))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "resource", "non-empty", "<empty>"));
            }

            if (string.IsNullOrWhiteSpace(ex.Field))
            {
                violations.Add(new TopologyDriftFinding("exception-policy", resource, "field", "non-empty", "<empty>"));
            }

            if (ForbiddenWildcardTokens.Contains(ex.Source)
                || ForbiddenWildcardTokens.Contains(ex.Resource)
                || ForbiddenWildcardTokens.Contains(ex.Field)
                || ForbiddenWildcardTokens.Contains(ex.Expected)
                || ForbiddenWildcardTokens.Contains(ex.Observed))
            {
                violations.Add(new TopologyDriftFinding(
                    "exception-policy",
                    resource,
                    "wildcard-or-ignore",
                    "exact-bounded-value",
                    $"{ex.Resource}.{ex.Field}:{ex.Expected}->{ex.Observed}"));
            }

            if (ex.IsProductionGrantWidening || IsStructuralProductionGrantWidening(ex))
            {
                violations.Add(new TopologyDriftFinding(
                    "exception-policy",
                    resource,
                    "production-grant-widening",
                    "denied",
                    $"source={ex.Source},resource={ex.Resource},field={ex.Field},expected={ex.Expected},observed={ex.Observed}"));
            }
        }

        return violations;
    }

    /// <summary>
    /// Compares <paramref name="observed"/> against <paramref name="expected"/> across every typed field
    /// with zero ignored fields, applying only validated exact-match bounded exceptions.
    /// </summary>
    /// <param name="expected">The canonical expected projection.</param>
    /// <param name="observed">The observed projection under verification.</param>
    /// <param name="approvedExceptions">Optional explicit bounded exceptions.</param>
    /// <param name="rejectPlaceholders">Whether unresolved placeholder tokens in <paramref name="observed"/> fail drift.</param>
    /// <returns>A <see cref="TopologyDriftComparisonResult"/> separating unapproved findings from matched bounded exceptions.</returns>
    public static TopologyDriftComparisonResult Compare(
        TopologyProjection expected,
        TopologyProjection observed,
        IReadOnlyList<BoundedTopologyException>? approvedExceptions = null,
        bool rejectPlaceholders = true)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(observed);

        IReadOnlyList<BoundedTopologyException> exceptions = approvedExceptions ?? [];
        IReadOnlyList<TopologyDriftFinding> exceptionViolations = ValidateExceptions(exceptions);
        IReadOnlyList<BoundedTopologyException> usableExceptions = exceptionViolations.Count == 0
            && expected.SourceName != AdminActivityReviewProjector.Source
            && observed.SourceName != AdminActivityReviewProjector.Source
            ? exceptions
            : [];

        List<TopologyDriftFinding> rawFindings = [];
        string source = observed.SourceName;

        // 1. Validate both sides before indexing. A duplicate in the baseline can hide drift.
        ValidateStructuralInvariants(expected, expected.SourceName, rejectPlaceholders, rawFindings);
        ValidateStructuralInvariants(observed, source, rejectPlaceholders, rawFindings);

        // 2. Conflict-guard posture & bound versions.
        ComparePosture(expected.Posture, observed.Posture, source, rawFindings);

        // 3. Workloads.
        CompareWorkloads(expected.Workloads, observed.Workloads, source, rawFindings);

        // 4. Components.
        CompareComponents(expected.Components, observed.Components, source, rawFindings);

        // 5. ACL rules.
        CompareAclRules(expected.AclRules, observed.AclRules, source, rawFindings);

        // 6. Subscriptions.
        CompareSubscriptions(expected.Subscriptions, observed.Subscriptions, source, rawFindings);

        // 7. Resiliency targets.
        CompareResiliencyTargets(expected.ResiliencyTargets, observed.ResiliencyTargets, source, rawFindings);

        // 8. Partition findings into bounded-exception matches vs unapproved drift.
        List<TopologyDriftFinding> unapproved = [.. exceptionViolations];
        List<TopologyDriftFinding> matched = [];
        HashSet<string> usedExceptionIds = new(StringComparer.Ordinal);

        // A route-key exception is only valid for the complete approved rule or subscription.
        HashSet<string> changedGrants = rawFindings
            .Where(static f => f.Field is not ("aclRule" or "subscription"))
            .Select(static f => f.Resource).ToHashSet(StringComparer.Ordinal);
        foreach (TopologyDriftFinding finding in rawFindings)
        {
            if (finding.Field is "aclRule" or "subscription" && changedGrants.Contains(finding.Resource))
            {
                unapproved.Add(finding);
                continue;
            }

            BoundedTopologyException? match = usableExceptions.FirstOrDefault(ex =>
                string.Equals(ex.Source, finding.Source, StringComparison.Ordinal)
                && string.Equals(ex.Resource, finding.Resource, StringComparison.Ordinal)
                && string.Equals(ex.Field, finding.Field, StringComparison.Ordinal)
                && string.Equals(ex.Expected, finding.Expected, StringComparison.Ordinal)
                && string.Equals(ex.Observed, finding.Observed, StringComparison.Ordinal));

            if (match is not null)
            {
                _ = usedExceptionIds.Add(match.ExceptionId);
                matched.Add(finding with { MatchedExceptionId = match.ExceptionId });
            }
            else
            {
                unapproved.Add(finding);
            }
        }

        List<BoundedTopologyException> unused = exceptions
            .Where(ex => !usedExceptionIds.Contains(ex.ExceptionId))
            .ToList();

        return new TopologyDriftComparisonResult(
            ExpectedSource: expected.SourceName,
            ObservedSource: observed.SourceName,
            UnapprovedFindings: unapproved,
            MatchedExceptionFindings: matched,
            UnusedExceptions: unused);
    }

    private static bool IsStructuralProductionGrantWidening(BoundedTopologyException ex)
    {
        if (ex.Field is "callerNamespace" or "callerTrustDomain" or "receiverTrustDomain" or "aclTrustDomain")
        {
            return !CataloguedIdentityTranslations.Contains(ex);
        }

        // Fail-closed: only explicitly enumerated local-dev/legacy-pre57 sources may carry non-production
        // deltas (and never when ClosureStory is production-permanent). All other sources (candidate,
        // production-*, apphost-publish, k8s-*, prod-*, aks-*, live-enforced, etc.) enforce non-widening.
        bool isProductionOrLiveEnforced =
            !NonProductionBoundedSources.Contains(ex.Source)
            || string.Equals(ex.ClosureStory, "production-permanent", StringComparison.OrdinalIgnoreCase);

        if (!isProductionOrLiveEnforced)
        {
            return false;
        }

        if (ex.Field is "adminProfile" or "hasOwnerEndpoint"
            || ex.Field is "principalType" or "permission" or "operation" or "deadlineMs" or "retries" or "requireAppChannel"
            || (ex.Field == "allowedTopics" && HasWidenedScopesSet(ex.Expected, ex.Observed))
            || (ex.Field == "protectedTopics" && !ParseCsvSet(ex.Expected).IsSubsetOf(ParseCsvSet(ex.Observed))))
        {
            return true;
        }

        // Default-open widening on ACL or delivery.
        if ((ex.Field.Contains("defaultAction", StringComparison.OrdinalIgnoreCase)
                || ex.Field.Contains("deliveryDefaultAction", StringComparison.OrdinalIgnoreCase))
            && string.Equals(ex.Expected, "deny", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ex.Observed, "deny", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // ACL rule action widening (deny -> allow).
        if (string.Equals(ex.Field, "action", StringComparison.Ordinal)
            && string.Equals(ex.Expected, "deny", StringComparison.OrdinalIgnoreCase)
            && string.Equals(ex.Observed, "allow", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Wildcard ACL grant widening.
        if ((ex.Field.Contains("operationPath", StringComparison.OrdinalIgnoreCase) || ex.Field.Contains("aclRule", StringComparison.OrdinalIgnoreCase))
            && (ex.Observed.Contains("/**", StringComparison.Ordinal) || ex.Observed.Contains("/*", StringComparison.Ordinal)))
        {
            return true;
        }

        // Promoting a non-actor state store to actorStateStore=true widens actor state authority.
        if (string.Equals(ex.Field, "actorStateStore", StringComparison.Ordinal)
            && string.Equals(ex.Expected, "False", StringComparison.OrdinalIgnoreCase)
            && string.Equals(ex.Observed, "True", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Any set-widening on component or subscription scopes (adding an app OR omitting scopes entirely,
        // which in Dapr grants global unrestricted access to every app in the namespace).
        if (string.Equals(ex.Field, "scopes", StringComparison.Ordinal)
            && HasWidenedScopesSet(ex.Expected, ex.Observed))
        {
            return true;
        }

        // Any set-widening on pub/sub publishingScopes or subscriptionScopes (adding an app topic grant
        // OR removing any listed app, which in Dapr widens that app to unrestricted all-topic access).
        if ((string.Equals(ex.Field, "publishingScopes", StringComparison.Ordinal)
                || string.Equals(ex.Field, "subscriptionScopes", StringComparison.Ordinal))
            && HasWidenedDaprScopeMap(ex.Expected, ex.Observed))
        {
            return true;
        }

        // Relaxing unbounded inbound pubsub retry (-1 -> finite).
        if (ex.Resource.Contains("pubsub:inbound", StringComparison.Ordinal)
            && string.Equals(ex.Field, "retryMaxRetries", StringComparison.Ordinal)
            && string.Equals(ex.Expected, "-1", StringComparison.Ordinal)
            && !string.Equals(ex.Observed, "-1", StringComparison.Ordinal))
        {
            return true;
        }

        // Adding extra unapproved ACL rules, subscriptions, workloads, or components in production/live-enforced lanes.
        if (string.Equals(ex.Expected, "<absent>", StringComparison.Ordinal)
            && (ex.Field.Equals("aclRule", StringComparison.Ordinal)
                || ex.Field.Equals("subscription", StringComparison.Ordinal)
                || ex.Field.Equals("workload", StringComparison.Ordinal)
                || ex.Field.Equals("component", StringComparison.Ordinal)))
        {
            return true;
        }

        return false;
    }

    private static bool HasWidenedScopesSet(string expectedCsv, string observedCsv)
    {
        HashSet<string> expected = ParseCsvSet(expectedCsv);
        HashSet<string> observed = ParseCsvSet(observedCsv);
        if (expected.Count > 0 && observed.Count == 0)
        {
            return true;
        }

        return observed.Any(item => !expected.Contains(item));
    }

    private static bool HasWidenedDaprScopeMap(string expectedMapRaw, string observedMapRaw)
    {
        Dictionary<string, HashSet<string>> expected = ParseScopeMapForWidening(expectedMapRaw);
        Dictionary<string, HashSet<string>> observed = ParseScopeMapForWidening(observedMapRaw);

        // Removing ANY listed app (whether explicit deny `app=` or restricted allowlist `app=t1`)
        // widens access in Dapr to unlisted-open (unrestricted all-topic access).
        foreach (string app in expected.Keys)
        {
            if (!observed.ContainsKey(app))
            {
                return true;
            }
        }

        // Adding any topic grant not present in expected widens access.
        foreach ((string app, HashSet<string> obsTopics) in observed)
        {
            if (!expected.TryGetValue(app, out HashSet<string>? expTopics))
            {
                if (obsTopics.Count > 0)
                {
                    return true;
                }

                continue;
            }

            if (obsTopics.Any(t => !expTopics.Contains(t)))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<string> ParseCsvSet(string raw)
        => string.IsNullOrWhiteSpace(raw) || string.Equals(raw, "<absent>", StringComparison.Ordinal) || string.Equals(raw, "<missing>", StringComparison.Ordinal)
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);

    private static Dictionary<string, HashSet<string>> ParseScopeMapForWidening(string raw)
    {
        Dictionary<string, HashSet<string>> result = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (string segment in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int idx = segment.IndexOf('=', StringComparison.Ordinal);
            if (idx <= 0)
            {
                continue;
            }

            string app = segment[..idx].Trim();
            string topicsRaw = segment[(idx + 1)..].Trim();
            result[app] = ParseCsvSet(topicsRaw);
        }

        return result;
    }

    private static void ValidateStructuralInvariants(
        TopologyProjection observed,
        string source,
        bool rejectPlaceholders,
        List<TopologyDriftFinding> findings)
    {
        HashSet<string> seenWorkloadAppIds = new(StringComparer.Ordinal);
        HashSet<string> seenWorkloadResources = new(StringComparer.Ordinal);
        foreach (WorkloadTopologyEntry w in observed.Workloads)
        {
            if (!seenWorkloadAppIds.Add(w.AppId))
            {
                findings.Add(new TopologyDriftFinding(source, w.AppId, "workload.appId", "unique", $"duplicate:{w.AppId}"));
            }

            if (!seenWorkloadResources.Add(w.ResourceName))
            {
                findings.Add(new TopologyDriftFinding(source, w.ResourceName, "workload.resourceName", "unique", $"duplicate:{w.ResourceName}"));
            }

            if (rejectPlaceholders)
            {
                CheckPlaceholder(source, w.AppId, "aclTrustDomain", w.AclTrustDomain, findings);
                CheckPlaceholder(source, w.AppId, "placementHostAddress", w.PlacementHostAddress, findings);
                CheckPlaceholder(source, w.AppId, "schedulerHostAddress", w.SchedulerHostAddress, findings);
                foreach (string principalRef in w.PrincipalReferences)
                {
                    CheckPlaceholder(source, w.AppId, "principalReferences", principalRef, findings);
                }

                foreach ((string bindingKey, string bindingValue) in w.ReaderAndStoreBindings)
                {
                    CheckPlaceholder(source, w.AppId, $"readerAndStoreBindings.{bindingKey}", bindingValue, findings);
                }
            }
        }

        Dictionary<string, ComponentTopologyEntry> componentMap = new(StringComparer.Ordinal);
        foreach (ComponentTopologyEntry c in observed.Components)
        {
            if (componentMap.ContainsKey(c.Name))
            {
                findings.Add(new TopologyDriftFinding(source, c.Name, "component.name", "unique", $"duplicate:{c.Name}"));
            }
            else
            {
                componentMap[c.Name] = c;
            }

            HashSet<string> seenScopes = new(StringComparer.Ordinal);
            foreach (string scope in c.Scopes)
            {
                if (!seenScopes.Add(scope))
                {
                    findings.Add(new TopologyDriftFinding(source, c.Name, "scopes", "unique", $"duplicate:{scope}"));
                }

                if (rejectPlaceholders)
                {
                    CheckPlaceholder(source, c.Name, "scopes", scope, findings);
                }
            }

            if (rejectPlaceholders)
            {
                CheckPlaceholder(source, c.Name, "physicalTarget", c.PhysicalTarget, findings);
                CheckPlaceholder(source, c.Name, "principalRef", c.PrincipalRef, findings);
                foreach ((string app, IReadOnlyList<string> topics) in c.PublishingScopes)
                {
                    CheckPlaceholder(source, c.Name, $"publishingScopes.{app}", app, findings);
                    foreach (string topic in topics)
                    {
                        CheckPlaceholder(source, c.Name, $"publishingScopes.{app}", topic, findings);
                    }
                }

                foreach ((string app, IReadOnlyList<string> topics) in c.SubscriptionScopes)
                {
                    CheckPlaceholder(source, c.Name, $"subscriptionScopes.{app}", app, findings);
                    foreach (string topic in topics)
                    {
                        CheckPlaceholder(source, c.Name, $"subscriptionScopes.{app}", topic, findings);
                    }
                }

                foreach ((string metaKey, string metaValue) in c.ProviderOwnedMetadata)
                {
                    CheckPlaceholder(source, c.Name, $"providerOwnedMetadata.{metaKey}", metaValue, findings);
                }

                if (c.AllowedTopics is not null)
                {
                    foreach (string topic in c.AllowedTopics)
                    {
                        CheckPlaceholder(source, c.Name, "allowedTopics", topic, findings);
                    }
                }

                if (c.ProtectedTopics is not null)
                {
                    foreach (string topic in c.ProtectedTopics)
                    {
                        CheckPlaceholder(source, c.Name, "protectedTopics", topic, findings);
                    }
                }
            }
        }

        // Duplicate ACL rules & placeholder checks.
        HashSet<string> seenAclKeys = new(StringComparer.Ordinal);
        foreach (AclRuleTopologyEntry rule in observed.AclRules)
        {
            if (!seenAclKeys.Add(rule.RuleKey))
            {
                findings.Add(new TopologyDriftFinding(source, rule.RuleKey, "aclRule", "unique", $"duplicate:{rule.RuleKey}"));
            }

            if (rejectPlaceholders)
            {
                CheckPlaceholder(source, rule.RuleKey, "callerAppId", rule.CallerAppId, findings);
                CheckPlaceholder(source, rule.RuleKey, "operationPath", rule.OperationPath, findings);
                CheckPlaceholder(source, rule.RuleKey, "callerNamespace", rule.CallerNamespace, findings);
                CheckPlaceholder(source, rule.RuleKey, "callerTrustDomain", rule.CallerTrustDomain, findings);
                CheckPlaceholder(source, rule.RuleKey, "receiverTrustDomain", rule.ReceiverTrustDomain, findings);
            }
        }

        // Duplicate subscriptions, unbound/non-pubsub checks & placeholder checks.
        HashSet<string> seenSubscriptions = new(StringComparer.Ordinal);
        foreach (SubscriptionTopologyEntry sub in observed.Subscriptions)
        {
            if (!seenSubscriptions.Add(sub.SubscriptionKey))
            {
                findings.Add(new TopologyDriftFinding(source, sub.SubscriptionKey, "subscription", "unique", $"duplicate:{sub.SubscriptionKey}"));
            }

            if (componentMap.Count > 0)
            {
                if (!componentMap.TryGetValue(sub.PubSubName, out ComponentTopologyEntry? pubsubComp))
                {
                    findings.Add(new TopologyDriftFinding(source, sub.SubscriptionKey, "pubsubName", "bound-component", $"unbound:{sub.PubSubName}"));
                }
                else if (!pubsubComp.Type.StartsWith("pubsub.", StringComparison.Ordinal))
                {
                    findings.Add(new TopologyDriftFinding(source, sub.SubscriptionKey, "pubsubName.type", "pubsub.*", pubsubComp.Type));
                }
            }

            if (rejectPlaceholders)
            {
                CheckPlaceholder(source, sub.SubscriptionKey, "topic", sub.Topic, findings);
                CheckPlaceholder(source, sub.SubscriptionKey, "deadLetterTopic", sub.DeadLetterTopic, findings);
                foreach (string scope in sub.Scopes)
                {
                    CheckPlaceholder(source, sub.SubscriptionKey, "scopes", scope, findings);
                }
            }
        }

        // Duplicate resiliency targets & unbound app/component checks.
        HashSet<string> seenTargets = new(StringComparer.Ordinal);
        foreach (ResiliencyTargetTopologyEntry target in observed.ResiliencyTargets)
        {
            if (!seenTargets.Add(target.TargetKey))
            {
                findings.Add(new TopologyDriftFinding(source, target.TargetKey, "resiliencyTarget", "unique", $"duplicate:{target.TargetKey}"));
            }

            if (string.Equals(target.TargetKind, "component", StringComparison.Ordinal)
                && componentMap.Count > 0
                && !componentMap.ContainsKey(target.TargetName))
            {
                findings.Add(new TopologyDriftFinding(source, target.TargetKey, "targetName", "bound-component", $"unbound:{target.TargetName}"));
            }

            if (string.Equals(target.TargetKind, "app", StringComparison.Ordinal)
                && seenWorkloadAppIds.Count > 0
                && !seenWorkloadAppIds.Contains(target.TargetName))
            {
                findings.Add(new TopologyDriftFinding(source, target.TargetKey, "targetName", "bound-workload", $"unbound:{target.TargetName}"));
            }
        }

        // Unbound workload references & reader bindings when components are declared in this projection.
        if (componentMap.Count > 0)
        {
            foreach (WorkloadTopologyEntry w in observed.Workloads)
            {
                foreach (string refComp in w.ReferencedComponents)
                {
                    if (!componentMap.TryGetValue(refComp, out ComponentTopologyEntry? comp))
                    {
                        findings.Add(new TopologyDriftFinding(source, w.AppId, "referencedComponents", "bound-component", $"unbound:{refComp}"));
                    }
                    else if (!comp.Scopes.Contains(w.AppId, StringComparer.Ordinal))
                    {
                        findings.Add(new TopologyDriftFinding(source, w.AppId, $"referencedComponents.{refComp}.scope", w.AppId, string.Join(",", comp.Scopes)));
                    }
                }

                foreach ((string configKey, string targetStore) in w.ReaderAndStoreBindings)
                {
                    if (targetStore.Contains(':', StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!componentMap.TryGetValue(targetStore, out ComponentTopologyEntry? boundComp))
                    {
                        findings.Add(new TopologyDriftFinding(source, w.AppId, $"readerBindings.{configKey}", "bound-component", $"unbound:{targetStore}"));
                    }
                    else if (!boundComp.Scopes.Contains(w.AppId, StringComparer.Ordinal))
                    {
                        findings.Add(new TopologyDriftFinding(source, w.AppId, $"readerBindings.{configKey}.scope", w.AppId, string.Join(",", boundComp.Scopes)));
                    }
                }
            }
        }
    }

    private static void ComparePosture(
        ConflictGuardPosture expected,
        ConflictGuardPosture observed,
        string source,
        List<TopologyDriftFinding> findings)
    {
        CompareScalar(source, "posture", "conflictGuardMode", expected.ConflictGuardMode, observed.ConflictGuardMode, findings);
        CompareScalar(source, "posture", "guardedInitRestorePosture", expected.GuardedInitRestorePosture, observed.GuardedInitRestorePosture, findings);
        CompareScalar(source, "posture", "daprRuntimeVersion", expected.DaprRuntimeVersion, observed.DaprRuntimeVersion, findings);
        CompareScalar(source, "posture", "daprSdkVersion", expected.DaprSdkVersion, observed.DaprSdkVersion, findings);
        CompareScalar(source, "posture", "aspireAppHostSdkVersion", expected.AspireAppHostSdkVersion, observed.AspireAppHostSdkVersion, findings);
        CompareScalar(source, "posture", "aspireHostingDaprVersion", expected.AspireHostingDaprVersion, observed.AspireHostingDaprVersion, findings);

        CompareDictionary(source, "posture", "qualifiedComponentVersions", expected.QualifiedComponentVersions, observed.QualifiedComponentVersions, findings);
    }

    private static void CompareWorkloads(
        IReadOnlyList<WorkloadTopologyEntry> expectedList,
        IReadOnlyList<WorkloadTopologyEntry> observedList,
        string source,
        List<TopologyDriftFinding> findings)
    {
        Dictionary<string, WorkloadTopologyEntry> expMap = ToFirstByKey(expectedList, static w => w.AppId);
        Dictionary<string, WorkloadTopologyEntry> obsMap = ToFirstByKey(observedList, static w => w.AppId);

        foreach (string appId in expMap.Keys.Union(obsMap.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expMap.TryGetValue(appId, out WorkloadTopologyEntry? exp);
            bool hasObs = obsMap.TryGetValue(appId, out WorkloadTopologyEntry? obs);

            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, appId, "workload", appId, "<missing>"));
                continue;
            }

            if (!hasExp && hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, appId, "workload", "<absent>", appId));
                continue;
            }

            CompareScalar(source, appId, "resourceName", exp!.ResourceName, obs!.ResourceName, findings);
            CompareScalar(source, appId, "receivingSidecarConfigName", exp.ReceivingSidecarConfigName, obs.ReceivingSidecarConfigName, findings);
            CompareScalar(source, appId, "receivingSidecarConfigFile", exp.ReceivingSidecarConfigFile, obs.ReceivingSidecarConfigFile, findings);
            CompareScalar(source, appId, "receivingPolicySha256", exp.ReceivingPolicySha256, obs.ReceivingPolicySha256, findings);
            CompareScalar(source, appId, "resiliencyPolicySha256", exp.ResiliencyPolicySha256, obs.ResiliencyPolicySha256, findings);
            CompareScalar(source, appId, "adminProfile", exp.AdminProfile, obs.AdminProfile, findings);
            CompareScalar(source, appId, "hasOwnerEndpoint", exp.HasOwnerEndpoint.ToString(), obs.HasOwnerEndpoint.ToString(), findings);
            CompareScalar(source, appId, "aclDefaultAction", exp.AclDefaultAction, obs.AclDefaultAction, findings);
            CompareScalar(source, appId, "aclTrustDomain", exp.AclTrustDomain, obs.AclTrustDomain, findings);
            CompareScalar(source, appId, "appHealthEnabled", exp.AppHealthEnabled.ToString(), obs.AppHealthEnabled.ToString(), findings);
            CompareScalar(source, appId, "appHealthPath", exp.AppHealthPath, obs.AppHealthPath, findings);
            CompareScalar(source, appId, "daprHttpPort", exp.DaprHttpPort?.ToString(CultureInfo.InvariantCulture), obs.DaprHttpPort?.ToString(CultureInfo.InvariantCulture), findings);
            CompareScalar(source, appId, "placementHostAddress", exp.PlacementHostAddress, obs.PlacementHostAddress, findings);
            CompareScalar(source, appId, "schedulerHostAddress", exp.SchedulerHostAddress, obs.SchedulerHostAddress, findings);
            CompareList(source, appId, "referencedComponents", exp.ReferencedComponents, obs.ReferencedComponents, findings);
            CompareList(source, appId, "mountedResourceFiles", exp.MountedResourceFiles, obs.MountedResourceFiles, findings);
            CompareScalar(source, appId, "mountsIsolatedEmptyResourcesDirectory", exp.MountsIsolatedEmptyResourcesDirectory.ToString(), obs.MountsIsolatedEmptyResourcesDirectory.ToString(), findings);
            CompareDictionary(source, appId, "readerAndStoreBindings", exp.ReaderAndStoreBindings, obs.ReaderAndStoreBindings, findings);
            CompareList(source, appId, "componentPathKeys", exp.ComponentPathKeys, obs.ComponentPathKeys, findings);
            CompareList(source, appId, "principalReferences", exp.PrincipalReferences, obs.PrincipalReferences, findings);
        }
    }

    private static void CompareComponents(
        IReadOnlyList<ComponentTopologyEntry> expectedList,
        IReadOnlyList<ComponentTopologyEntry> observedList,
        string source,
        List<TopologyDriftFinding> findings)
    {
        Dictionary<string, ComponentTopologyEntry> expMap = ToFirstByKey(expectedList, static c => c.Name);
        Dictionary<string, ComponentTopologyEntry> obsMap = ToFirstByKey(observedList, static c => c.Name);

        foreach (string name in expMap.Keys.Union(obsMap.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expMap.TryGetValue(name, out ComponentTopologyEntry? exp);
            bool hasObs = obsMap.TryGetValue(name, out ComponentTopologyEntry? obs);

            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, name, "component", name, "<missing>"));
                continue;
            }

            if (!hasExp && hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, name, "component", "<absent>", name));
                continue;
            }

            CompareScalar(source, name, "type", exp!.Type, obs!.Type, findings);
            CompareScalar(source, name, "version", exp.Version, obs.Version, findings);
            CompareScalar(source, name, "componentPathKey", exp.ComponentPathKey, obs.ComponentPathKey, findings);
            CompareScalar(source, name, "sourceFileName", exp.SourceFileName, obs.SourceFileName, findings);
            CompareScalar(source, name, "actorStateStore", exp.ActorStateStore?.ToString(), obs.ActorStateStore?.ToString(), findings);
            CompareScalar(source, name, "keyPrefix", exp.KeyPrefix, obs.KeyPrefix, findings);
            CompareScalar(source, name, "physicalTarget", exp.PhysicalTarget, obs.PhysicalTarget, findings);
            CompareScalar(source, name, "principalRef", exp.PrincipalRef, obs.PrincipalRef, findings);
            CompareList(source, name, "scopes", exp.Scopes, obs.Scopes, findings);
            CompareScalar(source, name, "enableDeadLetter", exp.EnableDeadLetter?.ToString(), obs.EnableDeadLetter?.ToString(), findings);
            CompareScalar(source, name, "deliveryDefaultAction", exp.DeliveryDefaultAction, obs.DeliveryDefaultAction, findings);
            CompareScalar(source, name, "publishingScopes", FormatScopeMap(exp.PublishingScopes), FormatScopeMap(obs.PublishingScopes), findings);
            CompareScalar(source, name, "subscriptionScopes", FormatScopeMap(exp.SubscriptionScopes), FormatScopeMap(obs.SubscriptionScopes), findings);
            CompareList(source, name, "allowedTopics", exp.AllowedTopics ?? [], obs.AllowedTopics ?? [], findings);
            CompareList(source, name, "protectedTopics", exp.ProtectedTopics ?? [], obs.ProtectedTopics ?? [], findings);
            CompareDictionary(source, name, "providerOwnedMetadata", exp.ProviderOwnedMetadata, obs.ProviderOwnedMetadata, findings);
        }
    }

    private static void CompareAclRules(
        IReadOnlyList<AclRuleTopologyEntry> expectedList,
        IReadOnlyList<AclRuleTopologyEntry> observedList,
        string source,
        List<TopologyDriftFinding> findings)
    {
        Dictionary<string, AclRuleTopologyEntry> expMap = ToFirstByKey(expectedList, static r => r.RuleKey);
        Dictionary<string, AclRuleTopologyEntry> obsMap = ToFirstByKey(observedList, static r => r.RuleKey);

        foreach (string key in expMap.Keys.Union(obsMap.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expMap.TryGetValue(key, out AclRuleTopologyEntry? exp);
            bool hasObs = obsMap.TryGetValue(key, out AclRuleTopologyEntry? obs);

            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, key, "aclRule", key, "<missing>"));
                continue;
            }

            if (!hasExp && hasObs)
            {
                // Run waivers and the publish drift report both identify legacy rules by key.
                // Pin their other fields too so changed authority cannot produce the same result.
                if (source is AppHostTopologyProjector.RunModeSourceName or AppHostTopologyProjector.PublishModeSourceName
                    && obs!.OperationPath == "/**"
                    && (obs.CallerAppId == "eventstore-admin" || obs.ReceiverAppId == "eventstore-admin"))
                {
                    string config = obs.ReceiverAppId == "eventstore-admin" ? "accesscontrol-eventstore-admin" : "accesscontrol";
                    exp = new(obs.ReceiverAppId, config, "allow", "public", obs.CallerAppId, "deny", "default", "public", "/**", obs.HttpVerb, "allow");
                }

                else if (source == DeployTemplateVariantProjector.PrimaryDeploySourceName
                    && obs!.OperationPath == "/**" && obs.CallerAppId == "eventstore-admin")
                {
                    const string Trust = "{env:DAPR_TRUST_DOMAIN|hexalith.io}";
                    exp = new("eventstore", "accesscontrol", "deny", Trust, "eventstore-admin", "deny",
                        "{env:DAPR_NAMESPACE|hexalith}", Trust, "/**", obs.HttpVerb, "allow");
                }

                findings.Add(new TopologyDriftFinding(source, key, "aclRule", "<absent>", key));
                if (exp is null || exp == obs)
                {
                    continue;
                }
            }

            CompareScalar(source, key, "configurationName", exp!.ConfigurationName, obs!.ConfigurationName, findings);
            CompareScalar(source, key, "receiverDefaultAction", exp.ReceiverDefaultAction, obs.ReceiverDefaultAction, findings);
            CompareScalar(source, key, "receiverTrustDomain", exp.ReceiverTrustDomain, obs.ReceiverTrustDomain, findings);
            CompareScalar(source, key, "callerDefaultAction", exp.CallerDefaultAction, obs.CallerDefaultAction, findings);
            CompareScalar(source, key, "callerNamespace", exp.CallerNamespace, obs.CallerNamespace, findings);
            CompareScalar(source, key, "callerTrustDomain", exp.CallerTrustDomain, obs.CallerTrustDomain, findings);
            CompareScalar(source, key, "action", exp.Action, obs.Action, findings);
            CompareScalar(source, key, "principalType", exp.AdminPolicy?.PrincipalType, obs.AdminPolicy?.PrincipalType, findings);
            CompareScalar(source, key, "permission", exp.AdminPolicy?.Permission, obs.AdminPolicy?.Permission, findings);
            CompareScalar(source, key, "operation", exp.AdminPolicy?.Operation, obs.AdminPolicy?.Operation, findings);
            CompareScalar(source, key, "deadlineMs", exp.AdminPolicy?.DeadlineMs.ToString(CultureInfo.InvariantCulture), obs.AdminPolicy?.DeadlineMs.ToString(CultureInfo.InvariantCulture), findings);
            CompareScalar(source, key, "retries", exp.AdminPolicy?.Retries.ToString(CultureInfo.InvariantCulture), obs.AdminPolicy?.Retries.ToString(CultureInfo.InvariantCulture), findings);
            CompareScalar(source, key, "requireAppChannel", exp.AdminPolicy?.RequireAppChannel.ToString(), obs.AdminPolicy?.RequireAppChannel.ToString(), findings);
        }
    }

    private static void CompareSubscriptions(
        IReadOnlyList<SubscriptionTopologyEntry> expectedList,
        IReadOnlyList<SubscriptionTopologyEntry> observedList,
        string source,
        List<TopologyDriftFinding> findings)
    {
        Dictionary<string, SubscriptionTopologyEntry> expMap = ToFirstByKey(expectedList, static s => s.SubscriptionKey);
        Dictionary<string, SubscriptionTopologyEntry> obsMap = ToFirstByKey(observedList, static s => s.SubscriptionKey);

        foreach (string key in expMap.Keys.Union(obsMap.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expMap.TryGetValue(key, out SubscriptionTopologyEntry? exp);
            bool hasObs = obsMap.TryGetValue(key, out SubscriptionTopologyEntry? obs);

            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, key, "subscription", key, "<missing>"));
                continue;
            }

            if (!hasExp && hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, key, "subscription", "<absent>", key));
                if (source != DeployTemplateVariantProjector.PrimaryDeploySourceName
                    || key != "pubsub:sample.counter.events:/events/idempotency-demo")
                {
                    continue;
                }

                exp = new("sample-counter-events", "pubsub", "sample.counter.events", "/events/idempotency-demo", null, false, ["sample"]);
            }

            CompareScalar(source, key, "name", exp!.Name, obs!.Name, findings);
            CompareScalar(source, key, "deadLetterTopic", exp.DeadLetterTopic, obs.DeadLetterTopic, findings);
            CompareScalar(source, key, "rawPayload", exp.RawPayload.ToString(), obs.RawPayload.ToString(), findings);
            CompareList(source, key, "scopes", exp.Scopes, obs.Scopes, findings);
        }
    }

    private static void CompareResiliencyTargets(
        IReadOnlyList<ResiliencyTargetTopologyEntry> expectedList,
        IReadOnlyList<ResiliencyTargetTopologyEntry> observedList,
        string source,
        List<TopologyDriftFinding> findings)
    {
        Dictionary<string, ResiliencyTargetTopologyEntry> expMap = ToFirstByKey(expectedList, static t => t.TargetKey);
        Dictionary<string, ResiliencyTargetTopologyEntry> obsMap = ToFirstByKey(observedList, static t => t.TargetKey);

        foreach (string key in expMap.Keys.Union(obsMap.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expMap.TryGetValue(key, out ResiliencyTargetTopologyEntry? exp);
            bool hasObs = obsMap.TryGetValue(key, out ResiliencyTargetTopologyEntry? obs);

            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, key, "resiliencyTarget", key, "<missing>"));
                continue;
            }

            if (!hasExp && hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, key, "resiliencyTarget", "<absent>", key));
                continue;
            }

            CompareScalar(source, key, "retryPolicy", exp!.RetryPolicy, obs!.RetryPolicy, findings);
            CompareScalar(source, key, "timeoutPolicy", exp.TimeoutPolicy, obs.TimeoutPolicy, findings);
            CompareScalar(source, key, "circuitBreakerPolicy", exp.CircuitBreakerPolicy, obs.CircuitBreakerPolicy, findings);
            CompareScalar(source, key, "retryPolicyMode", exp.RetryPolicyMode, obs.RetryPolicyMode, findings);
            CompareScalar(source, key, "retryMaxRetries", exp.RetryMaxRetries?.ToString(CultureInfo.InvariantCulture), obs.RetryMaxRetries?.ToString(CultureInfo.InvariantCulture), findings);
            CompareScalar(source, key, "retryMaxInterval", exp.RetryMaxInterval, obs.RetryMaxInterval, findings);
            CompareScalar(source, key, "timeoutDuration", exp.TimeoutDuration, obs.TimeoutDuration, findings);
            CompareScalar(source, key, "circuitBreakerMaxRequests", exp.CircuitBreakerMaxRequests?.ToString(CultureInfo.InvariantCulture), obs.CircuitBreakerMaxRequests?.ToString(CultureInfo.InvariantCulture), findings);
            CompareScalar(source, key, "circuitBreakerInterval", exp.CircuitBreakerInterval, obs.CircuitBreakerInterval, findings);
            CompareScalar(source, key, "circuitBreakerTimeout", exp.CircuitBreakerTimeout, obs.CircuitBreakerTimeout, findings);
            CompareScalar(source, key, "circuitBreakerTrip", exp.CircuitBreakerTrip, obs.CircuitBreakerTrip, findings);
        }
    }

    private static void CompareScalar(
        string source,
        string resource,
        string field,
        string? expected,
        string? observed,
        List<TopologyDriftFinding> findings)
    {
        if (!string.Equals(expected, observed, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(
                source,
                resource,
                field,
                expected ?? "<null>",
                observed ?? "<null>"));
        }
    }

    private static void CompareList(
        string source,
        string resource,
        string field,
        IReadOnlyList<string> expected,
        IReadOnlyList<string> observed,
        List<TopologyDriftFinding> findings)
    {
        string expValue = string.Join(",", expected.Order(StringComparer.Ordinal));
        string obsValue = string.Join(",", observed.Order(StringComparer.Ordinal));
        if (!string.Equals(expValue, obsValue, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(source, resource, field, expValue, obsValue));
        }
    }

    private static void CompareDictionary(
        string source,
        string resource,
        string fieldPrefix,
        IReadOnlyDictionary<string, string> expected,
        IReadOnlyDictionary<string, string> observed,
        List<TopologyDriftFinding> findings)
    {
        foreach (string key in expected.Keys.Union(observed.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            bool hasExp = expected.TryGetValue(key, out string? expVal);
            bool hasObs = observed.TryGetValue(key, out string? obsVal);
            if (hasExp && !hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, resource, $"{fieldPrefix}.{key}", expVal!, "<missing>"));
            }
            else if (!hasExp && hasObs)
            {
                findings.Add(new TopologyDriftFinding(source, resource, $"{fieldPrefix}.{key}", "<absent>", obsVal!));
            }
            else if (!string.Equals(expVal, obsVal, StringComparison.Ordinal))
            {
                findings.Add(new TopologyDriftFinding(source, resource, $"{fieldPrefix}.{key}", expVal!, obsVal!));
            }
        }
    }

    private static void CheckPlaceholder(
        string source,
        string resource,
        string field,
        string? value,
        List<TopologyDriftFinding> findings)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (value.Contains("{env:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("CHANGEME", StringComparison.OrdinalIgnoreCase)
            || value.Contains("TODO", StringComparison.Ordinal)
            || ContainsAngleBracketPlaceholder(value))
        {
            findings.Add(new TopologyDriftFinding(source, resource, $"{field}.placeholder", "resolved-non-placeholder", value));
        }
    }

    private static bool ContainsAngleBracketPlaceholder(string value)
    {
        foreach (Match match in AngleBracketPlaceholderRegex().Matches(value))
        {
            string token = match.Value;
            if (!AllowedAngleBracketSentinels.Contains(token)
                && !token.StartsWith("<redacted-", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"<[A-Za-z][A-Za-z0-9._-]*>", RegexOptions.CultureInvariant)]
    private static partial Regex AngleBracketPlaceholderRegex();

    private static Dictionary<string, T> ToFirstByKey<T>(IReadOnlyList<T> items, Func<T, string> keySelector)
    {
        Dictionary<string, T> map = new(StringComparer.Ordinal);
        foreach (T item in items)
        {
            string key = keySelector(item);
            _ = map.TryAdd(key, item);
        }

        return map;
    }

    private static string FormatScopeMap(IReadOnlyDictionary<string, IReadOnlyList<string>> map)
        => string.Join(";", map.OrderBy(static kv => kv.Key, StringComparer.Ordinal)
            .Select(static kv => $"{kv.Key}={string.Join(",", kv.Value)}"));
}
