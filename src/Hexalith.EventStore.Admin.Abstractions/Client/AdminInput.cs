using System.Globalization;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Security;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Validates values before binding a catalog route.</summary>
internal static class AdminInput
{
    /// <summary>Checks bounded nonblank text.</summary>
    internal static bool Text(string? value, int length = 256)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= length && !value.Any(char.IsControl)
            && !value.EnumerateRunes().Contains(Rune.ReplacementChar);

    /// <summary>Checks a public tenant.</summary>
    internal static bool Tenant(string? value) => TenantCanonicalizer.TryCanonicalize(value, out _);

    /// <summary>Checks a bounded audit identifier.</summary>
    internal static bool Identifier(string? value)
        => value is { Length: > 0 and <= 128 } && char.IsAsciiLetterOrDigit(value[0])
            && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':')
            && !UnsafeMarkerDetection.ContainsUnsafeMarker(value);

    /// <summary>Checks the export request.</summary>
    internal static bool Export(StreamExportRequest? request)
        => request is not null && Tenant(request.TenantId) && Text(request.Domain) && Text(request.AggregateId)
            && (string.Equals(request.Format, "JSON", StringComparison.OrdinalIgnoreCase)
                || string.Equals(request.Format, "CloudEvents", StringComparison.OrdinalIgnoreCase));

    /// <summary>Checks a dry run without echoing the payload.</summary>
    internal static bool Sandbox(SandboxCommandRequest? request)
    {
        if (request is null || !Text(request.CommandType) || request.AtSequence < 0
            || request.PayloadJson?.Length > 65_536 || request.UserId is not null && !Text(request.UserId)
            || request.CorrelationId is not null && !Identifier(request.CorrelationId))
        {
            return false;
        }

        if (string.IsNullOrEmpty(request.PayloadJson))
        {
            return true;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(request.PayloadJson);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Checks consistency scan parameters.</summary>
    internal static bool Checks(string? tenant, string? domain, IReadOnlyList<ConsistencyCheckType>? types)
        => Tenant(tenant) && (domain is null || Text(domain)) && types is { Count: > 0 and <= 4 }
            && types.All(Enum.IsDefined) && types.Distinct().Count() == types.Count;

    /// <summary>Checks audit pagination and filter bounds.</summary>
    internal static bool Audit(AdminAuditQueryFilter? filter, bool export)
        => filter is { Count: > 0 } && filter.Count <= (export ? 2000 : 500)
            && (!export || filter.Cursor is null) && !(filter.FromUtc > filter.ToUtc)
            && (filter.State is null || Enum.IsDefined(filter.State.Value));

    /// <summary>Encodes raw values once, leaving cursor contents opaque.</summary>
    internal static string? Bind(AdminMutationAuditCatalogEntry route, (string Name, object? Value)[] parameters)
    {
        string path = route.RouteTemplate!.TrimStart('/');
        List<string> query = [];
        foreach ((string name, object? value) in parameters)
        {
            if (value is null)
            {
                continue;
            }

            string raw = value switch
            {
                bool b => b ? "true" : "false",
                DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
            };
            if (name == "tenantId" && !TenantCanonicalizer.TryCanonicalize(raw, out raw))
            {
                return null;
            }

            int limit = name switch
            {
                "cursor" or "continuationToken" => 4096,
                "fields" => 2048,
                "backupId" or "component" => 128,
                "action" => 128,
                _ => 256,
            };
            if (!Text(raw, limit)
                || name == "backupId" && (!Identifier(raw) || raw.Contains('.') || raw.Contains(':'))
                || (name == "component" || name == "domain" && route.OperationKind == AdminAuditOperationKind.Deferred501)
                    && (!Identifier(raw) || raw.Contains(':'))
                || name is "auditId" or "operationId" or "correlationId" && !Identifier(raw)
                || name == "count" && value is int n && (n <= 0 || n > (route.ActionName == "audit.records.export" ? 2000 : 1000))
                || name == "intervalEvents" && value is <= 0
                || value is long position && (position < 0 || position == 0 && name is "at" or "sequenceNumber"))
            {
                return null;
            }

            string slot = "{" + name + "}";
            if (path.Contains(slot, StringComparison.Ordinal))
            {
                if (raw is "." or "..")
                {
                    return null;
                }

                path = path.Replace(slot, Uri.EscapeDataString(raw), StringComparison.Ordinal);
            }
            else
            {
                query.Add(name + "=" + Uri.EscapeDataString(raw));
            }
        }

        return path.Contains('{') ? null : query.Count == 0 ? path : path + "?" + string.Join('&', query);
    }
}
