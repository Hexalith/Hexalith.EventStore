using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Scrubs host workspace paths, bearer/JWT/API tokens, credentials, connection strings, raw payloads,
/// and tenant inventories from <see cref="TopologyDriftEvidenceDocument"/> prior to SHA-256 hashing,
/// and fails closed if any sensitive value survives into serialized evidence.
/// </summary>
internal static partial class TopologyEvidenceSanitizer
{
    private const string RedactedPath = "<redacted-path>";
    private const string RedactedToken = "<redacted-token>";
    private const string RedactedSecret = "<redacted-secret>";
    private const string RedactedConnectionString = "<redacted-connection-string>";
    private const string RedactedPayload = "<redacted-payload>";
    private const string RedactedTenant = "<redacted-tenant>";

    /// <summary>
    /// Returns a deeply sanitized copy of <paramref name="document"/> with all host paths, tokens,
    /// credentials, connection strings, raw payloads, and tenant inventories scrubbed.
    /// </summary>
    /// <param name="document">The unsanitized evidence document.</param>
    /// <param name="knownTenantIds">Optional explicit tenant identifiers to scrub.</param>
    /// <param name="knownRawPayloads">Optional explicit raw payload snippets to scrub.</param>
    /// <param name="knownSecrets">Optional explicit secret or token strings to scrub.</param>
    /// <returns>The sanitized <see cref="TopologyDriftEvidenceDocument"/> with <c>ContentSha256</c> cleared for hashing.</returns>
    public static TopologyDriftEvidenceDocument Sanitize(
        TopologyDriftEvidenceDocument document,
        IReadOnlyList<string>? knownTenantIds = null,
        IReadOnlyList<string>? knownRawPayloads = null,
        IReadOnlyList<string>? knownSecrets = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string tempPath = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        string Scrub(string value) => ScrubText(value, repoRoot, tempPath, userProfile, knownTenantIds, knownRawPayloads, knownSecrets);

        SortedDictionary<string, string> cleanDigests = new(StringComparer.Ordinal);
        foreach ((string path, string digest) in document.InputFileSha256Digests.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            string normalizedPath = path.Replace('\\', '/');
            string repoPrefix = repoRoot.Replace('\\', '/').TrimEnd('/') + "/";
            if (normalizedPath.StartsWith(repoPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalizedPath = normalizedPath[repoPrefix.Length..];
            }

            cleanDigests[Scrub(normalizedPath)] = Scrub(digest);
        }

        TopologyDriftFinding CleanFinding(TopologyDriftFinding finding)
        {
            bool opaque = finding.Field.StartsWith("providerOwnedMetadata", StringComparison.OrdinalIgnoreCase)
                || finding.Field.StartsWith("physicalTarget", StringComparison.Ordinal)
                || finding.Field.StartsWith("principalRef", StringComparison.Ordinal);
            string Value(string value) => opaque && value is not ("<absent>" or "<missing>" or "<null>")
                ? "<redacted-value>" : Scrub(value);
            return new(Scrub(finding.Source), Scrub(finding.Resource), Scrub(finding.Field),
                Value(finding.Expected), Value(finding.Observed),
                finding.MatchedExceptionId is null ? null : Scrub(finding.MatchedExceptionId));
        }

        List<TopologyDriftFinding> cleanUnapproved = [.. document.UnapprovedFindings.Select(CleanFinding)];
        List<TopologyDriftFinding> cleanMatched = [.. document.MatchedExceptionFindings.Select(CleanFinding)];

        List<ProviderLaneStatus> cleanLanes = document.LaneStatuses
            .Select(l => new ProviderLaneStatus(
                Scrub(l.LaneId),
                Scrub(l.Provider),
                Scrub(l.Scope),
                l.State,
                Scrub(l.Reason),
                Scrub(l.OwnerStory)))
            .ToList();

        List<LiveSidecarObservation> cleanObs = document.LiveObservations
            .Select(o => new LiveSidecarObservation(
                Scrub(o.AppId),
                Scrub(o.RuntimeVersion),
                o.EffectiveArgs.Select((arg, index) => Scrub(index > 0 && o.EffectiveArgs[index - 1] == "--config"
                    ? Path.GetFileName(arg.Replace('\\', '/')) : arg)).ToList(),
                o.LoadedComponents.OrderBy(static kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => Scrub(kv.Key), kv => Scrub(kv.Value), StringComparer.Ordinal),
                o.LoadedSubscriptions.Select(s => new SubscriptionTopologyEntry(
                    Scrub(s.Name),
                    Scrub(s.PubSubName),
                    Scrub(s.Topic),
                    Scrub(s.Route),
                    s.DeadLetterTopic is null ? null : Scrub(s.DeadLetterTopic),
                    s.RawPayload,
                    s.Scopes.Select(Scrub).ToList())).ToList(),
                o.AppHealthEndpointVerified,
                o.ResiliencyLoaded,
                Scrub(o.SanitizedLogs))
            {
                InputDigests = o.InputDigests.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                    .ToDictionary(pair => Scrub(pair.Key), pair => Scrub(pair.Value), StringComparer.Ordinal),
            })
            .ToList();

        JsonNode? CleanMapping(JsonElement item)
            => item.ValueKind switch
            {
                JsonValueKind.Object => new JsonObject(item.EnumerateObject()
                    .OrderBy(static p => p.Name, StringComparer.Ordinal)
                    .Select(p => KeyValuePair.Create(Scrub(p.Name), CleanMapping(p.Value)))),
                JsonValueKind.Array => new JsonArray([.. item.EnumerateArray().Select(CleanMapping)]),
                JsonValueKind.String => JsonValue.Create(Scrub(item.GetString()!)),
                _ => JsonValue.Create(item),
            };

        return document with
        {
            GitCommitSha = Scrub(document.GitCommitSha),
            ModelId = Scrub(document.ModelId),
            DaprRuntimeVersion = Scrub(document.DaprRuntimeVersion),
            InputFileSha256Digests = cleanDigests,
            EvaluatedSources = document.EvaluatedSources.Select(Scrub).Order(StringComparer.Ordinal).ToList(),
            UnapprovedFindings = cleanUnapproved,
            MatchedExceptionFindings = cleanMatched,
            LaneStatuses = cleanLanes,
            LiveObservations = cleanObs,
            ProbeOutcomes = document.ProbeOutcomes.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => Scrub(pair.Key), pair => Scrub(pair.Value), StringComparer.Ordinal),
            NormalizedMappings = [.. document.NormalizedMappings.Select(m => JsonSerializer.SerializeToElement(CleanMapping(m)))],
            UnprovenLimits = document.UnprovenLimits.Select(Scrub).ToList(),
            ContentSha256 = string.Empty,
        };
    }

    /// <summary>
    /// Verifies that no host path, bearer token, JWT, credential, connection string, raw payload,
    /// or tenant identifier survived into <paramref name="serializedJson"/> (checked against both raw
    /// serialized JSON and JSON-decoded/unescaped strings). Throws <see cref="InvalidOperationException"/>
    /// immediately on any leak.
    /// </summary>
    /// <param name="serializedJson">The serialized canonical JSON evidence text.</param>
    /// <param name="knownSensitiveValues">Optional list of raw secrets, payloads, paths, or tenant IDs that must never appear.</param>
    public static void AssertZeroSensitiveLeaks(
        string serializedJson,
        IReadOnlyList<string>? knownSensitiveValues = null)
    {
        ArgumentNullException.ThrowIfNull(serializedJson);

        List<string> inspectionSurfaces = [serializedJson];
        string decodedSurface = ExtractDecodedJsonText(serializedJson);
        if (!string.IsNullOrEmpty(decodedSurface))
        {
            inspectionSurfaces.Add(decodedSurface);
        }

        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string repoRootForward = repoRoot.Replace('\\', '/');

        foreach (string surface in inspectionSurfaces)
        {
            if (surface.Contains(repoRoot, StringComparison.OrdinalIgnoreCase)
                || surface.Contains(repoRootForward, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Evidence leak detected: host repository workspace path survived sanitization.");
            }

            if (PosixHostPathRegex().IsMatch(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: absolute POSIX host filesystem path survived sanitization.");
            }

            if (WindowsHostPathRegex().IsMatch(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: absolute Windows host filesystem path survived sanitization.");
            }

            if (BearerTokenRegex().IsMatch(surface) || JwtTokenRegex().IsMatch(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: bearer or JWT token survived sanitization.");
            }

            if (ConnectionStringRegex().IsMatch(surface) || UriCredentialsRegex().IsMatch(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: connection string or embedded credential URI survived sanitization.");
            }

            if (SecretAssignmentRegex().IsMatch(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: secret/password/token assignment survived sanitization.");
            }

            if (RawPayloadMarkerRegex().IsMatch(surface) || ContainsUnscrubbedNestedPayloadObject(surface))
            {
                throw new InvalidOperationException("Evidence leak detected: raw event/command payload survived sanitization.");
            }

            if (TenantPatternRegex().IsMatch(surface) || TopicTenantRegex().IsMatch(string.IsNullOrEmpty(decodedSurface) ? surface : decodedSurface))
            {
                throw new InvalidOperationException("Evidence leak detected: tenant identifier survived sanitization.");
            }

            if (knownSensitiveValues is not null)
            {
                foreach (string sensitive in knownSensitiveValues)
                {
                    if (string.IsNullOrWhiteSpace(sensitive))
                    {
                        continue;
                    }

                    string jsonEscaped = JsonSerializer.Serialize(sensitive);
                    string escapedInner = jsonEscaped.Length >= 2 ? jsonEscaped[1..^1] : jsonEscaped;
                    if (surface.Contains(sensitive, StringComparison.OrdinalIgnoreCase)
                        || surface.Contains(escapedInner, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("Evidence leak detected: caller-supplied sensitive value survived sanitization.");
                    }
                }
            }
        }
    }

    private static string ScrubText(
        string input,
        string repoRoot,
        string tempPath,
        string userProfile,
        IReadOnlyList<string>? knownTenantIds,
        IReadOnlyList<string>? knownRawPayloads,
        IReadOnlyList<string>? knownSecrets)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        string text = input;

        // 1. Scrub explicit caller-known values first (secrets, raw payloads, tenant IDs).
        if (knownSecrets is not null)
        {
            foreach (string secret in knownSecrets.Where(static s => !string.IsNullOrWhiteSpace(s)).OrderByDescending(static s => s.Length))
            {
                text = text.Replace(secret, RedactedSecret, StringComparison.OrdinalIgnoreCase);
            }
        }

        if (knownRawPayloads is not null)
        {
            foreach (string payload in knownRawPayloads.Where(static p => !string.IsNullOrWhiteSpace(p)).OrderByDescending(static p => p.Length))
            {
                text = text.Replace(payload, RedactedPayload, StringComparison.Ordinal);
            }
        }

        if (knownTenantIds is not null)
        {
            foreach (string tenant in knownTenantIds.Where(static t => !string.IsNullOrWhiteSpace(t)).OrderByDescending(static t => t.Length))
            {
                text = text.Replace(tenant, RedactedTenant, StringComparison.OrdinalIgnoreCase);
            }
        }

        // 2. Scrub generic sensitive classes & balanced payloads, scrubbing full host paths BEFORE
        //    workspace/temp/profile prefix replacement so `/tmp/secret-run/...` never leaks a suffix.
        text = ScrubBalancedPayloadContainers(text);
        text = BearerTokenRegex().Replace(text, RedactedToken);
        text = JwtTokenRegex().Replace(text, RedactedToken);
        text = ConnectionStringRegex().Replace(text, RedactedConnectionString);
        text = UriCredentialsRegex().Replace(text, RedactedConnectionString);
        text = SecretAssignmentRegex().Replace(text, RedactedSecret);
        text = RawPayloadMarkerRegex().Replace(text, RedactedPayload);
        text = TopicTenantRegex().Replace(text, RedactedTenant);
        text = TenantPatternRegex().Replace(text, RedactedTenant);
        text = PosixHostPathRegex().Replace(text, RedactedPath);
        text = WindowsHostPathRegex().Replace(text, RedactedPath);

        // 3. Scrub any remaining custom workspace, temp, or user-profile paths including trailing path segments.
        foreach (string prefix in new[]
        {
            repoRoot,
            repoRoot.Replace('\\', '/'),
            tempPath,
            tempPath.Replace('\\', '/'),
            userProfile,
            userProfile.Replace('\\', '/'),
        })
        {
            if (!string.IsNullOrWhiteSpace(prefix) && prefix.Length > 3)
            {
                text = Regex.Replace(
                    text,
                    Regex.Escape(prefix) + @"[^\s""',;]*",
                    RedactedPath,
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
        }

        return text;
    }

    private static string ExtractDecodedJsonText(string serializedJson)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(serializedJson);
            StringBuilder sb = new();
            AppendJsonStrings(doc.RootElement, sb);
            return sb.ToString();
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static void AppendJsonStrings(JsonElement element, StringBuilder sb)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty prop in element.EnumerateObject())
                {
                    _ = sb.Append(prop.Name).Append(' ');
                    AppendJsonStrings(prop.Value, sb);
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    AppendJsonStrings(item, sb);
                }

                break;
            case JsonValueKind.String:
                _ = sb.Append(element.GetString()).Append('\n');
                break;
        }
    }

    private static string ScrubBalancedPayloadContainers(string input)
    {
        string current = input;
        while (true)
        {
            Match match = PayloadContainerStartRegex().Match(current);
            if (!match.Success)
            {
                return current;
            }

            int openIndex = match.Index + match.Length - 1;
            char openChar = current[openIndex];
            char closeChar = openChar == '[' ? ']' : '}';
            bool escapedJsonMode = match.Value.StartsWith("\\\"", StringComparison.Ordinal);
            int endIndex = FindBalancedContainerEnd(current, openIndex, openChar, closeChar, escapedJsonMode);
            if (endIndex < 0)
            {
                return current[..match.Index] + RedactedPayload;
            }

            current = current[..match.Index] + RedactedPayload + current[(endIndex + 1)..];
        }
    }

    private static bool ContainsUnscrubbedNestedPayloadObject(string input)
        => PayloadContainerStartRegex().IsMatch(input);

    private static int FindBalancedContainerEnd(
        string text,
        int openIndex,
        char openChar,
        char closeChar,
        bool escapedJsonMode)
    {
        int depth = 0;
        bool inString = false;
        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (escapedJsonMode)
            {
                if (c == '\\' && i + 1 < text.Length)
                {
                    char next = text[i + 1];
                    if (next == '"')
                    {
                        inString = !inString;
                        i++;
                        continue;
                    }

                    if (inString)
                    {
                        i++;
                        continue;
                    }
                }

                if (inString)
                {
                    continue;
                }
            }
            else
            {
                if (inString)
                {
                    if (c == '\\' && i + 1 < text.Length)
                    {
                        i++;
                        continue;
                    }

                    if (c == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    continue;
                }
            }

            if (c == openChar)
            {
                depth++;
            }
            else if (c == closeChar)
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}", RegexOptions.CultureInvariant)]
    private static partial Regex JwtTokenRegex();

    [GeneratedRegex(@"(?:(?:Host|Server|Endpoint)\s*=\s*[^;""'\s]+(?:;[^""'\r\n]+)+|\bhost\s*=\s*[^\s""']+(?:\s+(?:port|user|password|dbname|sslmode|hostaddr|connect_timeout|sslrootcert)\s*=\s*[^\s""']+)+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ConnectionStringRegex();

    [GeneratedRegex(@"(?:postgres(?:ql)?|amqp|amqps|redis|rediss|mongodb|sb)://[^/\s""']+:[^@\s""']+@[^\s""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UriCredentialsRegex();

    [GeneratedRegex(@"(?:\\?[""'])?\b(password|passwd|masterKey|SharedAccessKey|AccountKey|client_secret|signingKey|APP_API_TOKEN|DAPR_API_TOKEN|dapr-api-token)\b(?:\\?[""'])?\s*[:=]\s*(?!\\?[""']?(?:<|\\u003[cC])redacted-)(?:\\?""(?:\\.|[^""\\])+\\?""|'(?:\\.|[^'\\])+'|[^\s,;""'\}\]]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretAssignmentRegex();

    [GeneratedRegex(@"(?:\\?""(?:rawPayload|payload)\\?""\s*:\s*|\b(?:rawPayload|payload)\s*=\s*)(?:\{|\[)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PayloadContainerStartRegex();

    [GeneratedRegex(@"(?:\\?""(?:rawPayload|payload)\\?""\s*:\s*\\?""(?:\\.|[^""\\])*\\?""|\brawPayload\s*=\s*(?:""[^""]*""|[^\s,;]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RawPayloadMarkerRegex();

    // D6 topic identities can occur in scope maps, route keys, findings, and broker diagnostics.
    [GeneratedRegex(@"(?<![a-z0-9_-])[a-z0-9_-]+(?=\.[a-z0-9_-]+\.events\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TopicTenantRegex();

    [GeneratedRegex(@"\b(?:tenant-[a-z0-9][a-z0-9_-]*|alpha|acme|globex)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TenantPatternRegex();

    [GeneratedRegex(@"(?:/(?:home|Users|tmp|var|opt|root|mnt|workspaces|private|srv)/[^\s""',;]+)", RegexOptions.CultureInvariant)]
    private static partial Regex PosixHostPathRegex();

    [GeneratedRegex(@"[A-Za-z]:\\(?:\\|(?![uU][0-9A-Fa-f]{4}))[^\s""',;]+", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsHostPathRegex();
}
