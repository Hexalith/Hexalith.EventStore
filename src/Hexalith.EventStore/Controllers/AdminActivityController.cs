using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Queries;
using AuthorizationFailureReason = Hexalith.EventStore.Contracts.Authorization.AuthorizationFailureReason;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Controllers;

/// <summary>Reads the producer's verified activity window under local human and resource authority.</summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = EventStoreHttpHostSecurityExtensions.HumanPolicy)]
public sealed class AdminActivityController(
    DaprAppChannelTokenValidator channel, ITenantValidator tenants, IRbacValidator rbac, DaprClient dapr,
    IOptions<CommandStatusOptions> options, IDataProtectionProvider protection, TimeProvider time) : ControllerBase
{
    private const string QueryType = "eventstore.admin.streams.activity.v1";
    private const int MaximumEntries = 1000;
    // At most 64 + 64 + 256 ASCII identity characters, plus JSON keys, two Int64s, UTC and status.
    // The compact producer representation fits in 1 KiB per entry including delimiters.
    private const int MaximumWindowBytes = MaximumEntries * 1024 + 2;
    private readonly QueryCursorCodec _codec = new(protection, QueryType);

    /// <summary>Returns one authorized page without modifying the index or consulting actors.</summary>
    [HttpGet("/internal/admin/v1/streams/activity")]
    public async Task<IActionResult> ActivityAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!channel.IsValid(Request))
        {
            return StatusCode(401);
        }

        if (Request.Headers.TryGetValue(EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName, out var callers)
            && (callers.Count != 1 || callers[0] != "eventstore-admin"))
        {
            return StatusCode(403);
        }

        int error = AdminActivityRequest.Admit(HttpContext, out AdminActivityRequest? request);
        if (request is null)
        {
            return StatusCode(error);
        }

        string scope = BuildScope(request);
        DateTimeOffset now = time.GetUtcNow();
        if (!TryReadCursor(request, scope, now, out ActivityCursor? cursor))
        {
            return StatusCode(400);
        }

        // A deployment requiring actor decisions cannot authorize this local-only read.
        if (!SupportsLocalRead(tenants, rbac))
        {
            return StatusCode(503);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            TenantValidationResult tenant = await tenants.ValidateAsync(User, request.TenantId, deadline.Token)
                .WaitAsync(deadline.Token).ConfigureAwait(false);
            if (tenant is null || tenant.ReasonCode is AuthorizationFailureReason.TenantUnavailable
                or AuthorizationFailureReason.AuthorizationServiceUnavailable)
            {
                return StatusCode(503);
            }

            if (!tenant.IsAuthorized || (tenant.CanonicalTenantId is not null && tenant.CanonicalTenantId != request.TenantId))
            {
                return StatusCode(403);
            }

            StreamActivityPage? page = await ReadPageAsync(request, scope, cursor, deadline.Token).ConfigureAwait(false);
            return page is null ? StatusCode(503) : Ok(page);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Neither state nor decision failures may turn into empty results or leak exception data.
            return StatusCode(503);
        }
    }

    /// <summary>Checks the selected validators without running a tenant decision or contacting an actor.</summary>
    internal static bool SupportsLocalRead(ITenantValidator tenants, IRbacValidator rbac)
        => tenants is not ActorTenantValidator && rbac is not ActorRbacValidator;

    private string BuildScope(AdminActivityRequest request)
    {
        var claims = User.Claims.Where(c => c.Type is not ("iat" or "nbf" or "exp" or "jti"))
            .OrderBy(c => c.Type, StringComparer.Ordinal).ThenBy(c => c.Value, StringComparer.Ordinal)
            .Select(c => new { c.Type, c.Value, c.ValueType, c.Issuer });
        string authority = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(claims)));
        return QueryCursorScope.Create().Add("authority", authority)
            .Add("tenant", request.TenantId).Add("domain", request.Domain)
            .Add("count", request.Count.ToString(CultureInfo.InvariantCulture)).Build();
    }

    private bool TryReadCursor(AdminActivityRequest request, string scope, DateTimeOffset now, out ActivityCursor? cursor)
    {
        cursor = null;
        if (request.ContinuationToken is null)
        {
            return true;
        }

        if (!_codec.TryDecode(request.ContinuationToken, QueryType, scope, out string? position, out _) || position is null)
        {
            return false;
        }

        try
        {
            cursor = JsonSerializer.Deserialize<ActivityCursor>(position);
            return cursor is { Last: not null } && cursor.ExpiresAtUtc > now && cursor.ExpiresAtUtc <= now.AddMinutes(5)
                && cursor.Last.IsValid(now) && request.Includes(cursor.Last.TenantId, cursor.Last.Domain);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static List<StreamSummary>? ReadWindow(ReadOnlySpan<byte> bytes, JsonSerializerOptions json, CancellationToken ct)
    {
        if (bytes.IsEmpty || bytes.Length > MaximumWindowBytes)
        {
            return null;
        }

        var reader = new Utf8JsonReader(bytes);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
        {
            return null;
        }

        // Keep the producer's naming and converters, but never resolve conflicting evidence by field order.
        var strict = new JsonSerializerOptions(json) { AllowDuplicateProperties = false };
        List<StreamSummary> window = [];
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            ct.ThrowIfCancellationRequested();
            if (window.Count == MaximumEntries || reader.TokenType != JsonTokenType.StartObject
                || JsonSerializer.Deserialize<StreamSummary>(ref reader, strict) is not { } entry)
            {
                return null;
            }

            window.Add(entry);
        }

        return window.Count > 0 && reader.TokenType == JsonTokenType.EndArray && !reader.Read() ? window : null;
    }

    private async Task<StreamActivityPage?> ReadPageAsync(
        AdminActivityRequest request, string scope, ActivityCursor? cursor, CancellationToken ct)
    {
        ReadOnlyMemory<byte> bytes = await dapr.GetByteStateAsync(
            options.Value.StateStoreName, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong,
            cancellationToken: ct).WaitAsync(ct).ConfigureAwait(false);
        List<StreamSummary>? window = ReadWindow(bytes.Span, dapr.JsonSerializerOptions, ct);
        if (window is null)
        {
            return null;
        }

        DateTimeOffset observed = time.GetUtcNow();
        DateTimeOffset watermark = default;
        HashSet<(string, string, string)> identities = [];
        List<StreamActivity> matches = [];
        foreach (StreamSummary summary in window)
        {
            ct.ThrowIfCancellationRequested();
            var row = new StreamActivity(summary.TenantId, summary.Domain, summary.AggregateId,
                summary.LastEventSequence, summary.LastActivityUtc, null, null, null);
            if (!row.IsValid(observed) || summary.EventCount != row.CommittedPosition
                || !identities.Add((row.TenantId, row.Domain, row.AggregateId)))
            {
                return null;
            }

            if (row.LastActivityUtc > watermark)
            {
                watermark = row.LastActivityUtc;
            }

            if (!request.Includes(row.TenantId, row.Domain))
            {
                continue;
            }

            RbacValidationResult decision = await rbac.ValidateAsync(User, row.TenantId, row.Domain,
                AdminActivityRequest.Permission, "query", ct, row.AggregateId).WaitAsync(ct).ConfigureAwait(false);
            if (decision is null || decision.ReasonCode == AuthorizationFailureReason.AuthorizationServiceUnavailable)
            {
                return null;
            }

            if (decision.IsAuthorized)
            {
                matches.Add(row);
            }
        }

        TimeSpan age = observed - watermark;
        if (StreamActivityPage.Classify(age) is not { } status)
        {
            return null;
        }

        matches.Sort(StreamActivity.Compare);
        List<StreamActivity> page = [.. matches.Where(row => cursor is null || StreamActivity.Compare(row, cursor.Last) > 0)
            .Take(request.Count + 1)];
        string? next = null;
        if (page.Count > request.Count)
        {
            page.RemoveAt(request.Count);
            var position = new ActivityCursor(page[^1], cursor?.ExpiresAtUtc ?? observed.AddMinutes(5));
            next = _codec.Encode(QueryType, scope, JsonSerializer.Serialize(position));
        }

        ct.ThrowIfCancellationRequested();
        return page.All(row => request.Includes(row.TenantId, row.Domain) && row.IsValid(watermark))
            ? new StreamActivityPage(page, matches.Count, next, true, observed, status,
                StreamActivityPage.AgeUpperBound(observed, watermark))
            : null;
    }
}
