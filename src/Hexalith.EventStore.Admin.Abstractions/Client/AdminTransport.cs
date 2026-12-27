using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.Abstractions.Models.Health;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Binds the catalog once and performs one HTTP exchange per call.</summary>
internal sealed class AdminTransport(HttpClient client)
{
    private const string Correlation = "X-Correlation-ID";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                static info =>
                {
                    foreach (JsonPropertyInfo property in info.Properties)
                    {
                        // Older sidecars omit provenance. The zero value means NotConfigured.
                        if (property.AssociatedParameter is { IsNullable: true }
                            || info.Type == typeof(DaprSidecarInfo) && property.PropertyType == typeof(RemoteMetadataStatus))
                        {
                            property.IsRequired = false;
                        }
                    }
                },
            },
        },
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new EventDetailJsonConverter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly JsonSerializerOptions Strict = new(Json)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    /// <summary>Validates and binds a typed facet operation.</summary>
    internal Task<AdminResult<T>> SendAsync<T>(string action, CancellationToken ct,
        (string Name, object? Value)[]? parameters = null, object? body = null, bool valid = true)
    {
        AdminMutationAuditCatalogEntry route = AdminMutationAuditCatalog.GetRequired(action);
        parameters ??= [];
        string? path = valid ? AdminInput.Bind(route, parameters) : null;
        if (path is null)
        {
            return Task.FromResult(new AdminResult<T>(AdminOutcome.Validation));
        }

        return ExchangeAsync<T>(new HttpMethod(route.HttpMethod!), path, body, ct, route, parameters);
    }

    /// <summary>Handles legacy CLI methods with the same serialization and outcome policy.</summary>
    internal async Task<AdminResult<T>> ExchangeAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct,
        AdminMutationAuditCatalogEntry? route = null, (string Name, object? Value)[]? parameters = null)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("//", StringComparison.Ordinal)
            || path.Contains('\\') || Uri.TryCreate(path, UriKind.Absolute, out _) && !path.StartsWith('/'))
        {
            return new(AdminOutcome.Validation);
        }

        string correlation = UniqueIdHelper.GenerateSortableUniqueStringId();
        bool mutation = route?.OperationKind == AdminAuditOperationKind.StateMutating || route is null && method != HttpMethod.Get;
        string? operation = body switch
        {
            RestoredBackupAdmissionRequest admission => admission.AdmissionId,
            CryptoShreddingWorkflowRequest workflow => workflow.Identity.WorkflowId,
            _ => mutation ? UniqueIdHelper.GenerateSortableUniqueStringId() : null,
        };
        AdminResult<T> result = new(AdminOutcome.Unknown) { CorrelationId = correlation, OperationId = operation };
        try
        {
            using HttpRequestMessage request = new(method, path);
            request.Headers.Add(Correlation, correlation);
            if (method != HttpMethod.Get)
            {
                request.Options.Set(GovernedCommandRequest.SingleAttempt, true);
            }

            if (operation is not null)
            {
                if (!AdminInput.Identifier(operation))
                {
                    return new(AdminOutcome.Validation);
                }

                request.Headers.Add(AdminAuditHeaders.IdempotencyKey, operation);
            }

            if (route is not null && AdminPlatformScopeCatalog.ForAction(
                "Hexalith.EventStore.Admin.Server.Controllers." + route.ControllerType, route.ControllerAction!) is not null
                && parameters?.Any(p => p.Name == "tenantId" && p.Value is not null) != true)
            {
                request.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
            }

            if (body is not null || method == HttpMethod.Post)
            {
                byte[] payload = JsonSerializer.SerializeToUtf8Bytes(body ?? new { }, JsonSerializerOptions.Web);
                if (payload.Length > (route?.ActionName == "backups.import-stream.deferred" ? 10_485_760 : 1_048_576))
                {
                    return new(AdminOutcome.Validation);
                }

                request.Content = new ByteArrayContent(payload);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            }

            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(client.Timeout == Timeout.InfiniteTimeSpan ? TimeSpan.FromSeconds(30) : client.Timeout);
            using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            int status = (int)response.StatusCode;
            string? auditId = Header(response, AdminAuditHeaders.AuditId);
            string? operationId = Header(response, AdminAuditHeaders.OperationId);
            string? state = Header(response, AdminAuditHeaders.AuditState);
            result = result with
            {
                Status = status,
                AuditId = auditId,
                OperationId = operation ?? operationId,
                CorrelationId = Header(response, Correlation) ?? correlation,
            };

            bool terminalFailure = mutation && status == 422 && state == "failed" && operation == operationId
                && MessageIdGrammar.IsValid(auditId, 2) && typeof(T) == typeof(AdminOperationResult);
            if (status is not (200 or 202) || route?.OperationKind == AdminAuditOperationKind.Deferred501)
            {
                AdminOutcome outcome = status switch
                {
                    400 or 413 or 422 => AdminOutcome.Validation,
                    401 or 403 => AdminOutcome.Denied,
                    404 => AdminOutcome.NotFound,
                    409 or 412 => AdminOutcome.Conflict,
                    501 => AdminOutcome.Deferred,
                    429 => AdminOutcome.Throttled,
                    408 or 504 => AdminOutcome.Timeout,
                    500 or 502 or 503 => AdminOutcome.Unavailable,
                    >= 200 and < 300 when route?.OperationKind == AdminAuditOperationKind.Deferred501 => AdminOutcome.Deferred,
                    _ => AdminOutcome.Unknown,
                };
                Dictionary<string, string> fields = await AdminProblems.ReadAsync(response.Content, status, deadline.Token).ConfigureAwait(false);
                if (terminalFailure && fields.GetValueOrDefault("state") == "failed"
                    && fields.GetValueOrDefault("success") == "false" && fields.GetValueOrDefault("auditId") == auditId
                    && AdminInput.Identifier(fields.GetValueOrDefault("operationId")))
                {
                    outcome = AdminOutcome.Failed;
                }

                if (outcome == AdminOutcome.Deferred)
                {
                    AdminProblems.Deferred(route, fields);
                }

                TimeSpan? wait = response.Headers.RetryAfter?.Delta ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow;
                if (wait is null && int.TryParse(fields.GetValueOrDefault("retryAfter"), out int seconds))
                {
                    wait = TimeSpan.FromSeconds(seconds);
                }

                return result with
                {
                    Outcome = outcome,
                    Fields = fields,
                    Retryable = !mutation && fields.GetValueOrDefault("retryable") != "false"
                        && outcome is AdminOutcome.Throttled or AdminOutcome.Timeout or AdminOutcome.Unavailable,
                    RetryAfter = wait >= TimeSpan.Zero && wait <= TimeSpan.FromDays(1) ? wait : null,
                    CorrelationId = Header(response, Correlation) ?? fields.GetValueOrDefault("correlationId") ?? correlation,
                    AuditId = auditId ?? fields.GetValueOrDefault("auditId"),
                    OperationId = operationId ?? fields.GetValueOrDefault("operationId") ?? operation,
                };
            }

            if (!mutation && status != 200)
            {
                return result;
            }

            T? value;
            if (mutation && status == 202 && (typeof(T) == typeof(RestoredBackupAdmissionResult)
                || typeof(T) == typeof(CryptoShreddingWorkflowDecision)))
            {
                // A coordinator receipt can replace the domain reply on the same route.
                JsonElement payload = await response.Content.ReadFromJsonAsync<JsonElement>(Json, deadline.Token).ConfigureAwait(false);
                if (payload.ValueKind != JsonValueKind.Object)
                {
                    return result with { Outcome = AdminOutcome.Malformed };
                }

                if (payload.TryGetProperty("operationId", out _))
                {
                    AdminOperationResult? alternate = payload.Deserialize<AdminOperationResult>(Json);
                    if (state is not ("accepted" or "pending" or "indeterminate") || alternate?.State != state
                        || alternate.AuditId != auditId || operationId != operation || !MessageIdGrammar.IsValid(auditId, 2)
                        || !AdminInput.Identifier(alternate.OperationId))
                    {
                        return result with { Outcome = AdminOutcome.Malformed };
                    }

                    return result with { Outcome = state == "accepted" ? AdminOutcome.Accepted : AdminOutcome.EvidencePending };
                }

                value = payload.Deserialize<T>(Strict);
            }
            else
            {
                value = await ReadValueAsync<T>(response.Content, deadline.Token).ConfigureAwait(false);
            }

            if (value is null || !Valid(value))
            {
                return result with { Outcome = AdminOutcome.Malformed };
            }

            if (value is AdminAuditDetail detail)
            {
                return Audit(result, value, detail, parameters ?? []);
            }

            if (!mutation)
            {
                return result with { Outcome = AdminOutcome.Read, Value = value };
            }

            AdminOperationResult? receipt = value as AdminOperationResult;
            bool confirmed = status == 200 && state == "succeeded" && MessageIdGrammar.IsValid(auditId, 2)
                && operationId == operation && value switch
                {
                    AdminOperationResult submitted => submitted.Success && submitted.AuditId == auditId
                        && submitted.State is null or "succeeded" && submitted.ErrorCode is null,
                    RestoredBackupAdmissionResult admission => admission.State == RestoredBackupAdmissionState.Accepted
                        && admission.ReasonCode == RestoredBackupAdmissionResult.AcceptedCode,
                    _ => false,
                };
            AdminOutcome decision = confirmed ? AdminOutcome.Succeeded
                : state is "failed" or "denied" or "cancelled" || receipt?.State is "failed" or "denied" or "cancelled" ? AdminOutcome.Failed
                : state is "pending" or "indeterminate" || receipt?.State is "pending" or "indeterminate" ? AdminOutcome.EvidencePending
                : status == 202 || state == "accepted" ? AdminOutcome.Accepted
                : receipt is { Success: false } ? AdminOutcome.Failed : AdminOutcome.EvidencePending;
            if (receipt is not null)
            {
                if (!AdminInput.Identifier(receipt.OperationId) || receipt.AuditId is not null && !AdminInput.Identifier(receipt.AuditId))
                {
                    return result with { Outcome = AdminOutcome.Malformed };
                }

                result = result with { AuditId = auditId ?? receipt.AuditId, OperationId = operation ?? operationId ?? receipt.OperationId };
                value = (T)(object)(receipt with
                {
                    AuditId = result.AuditId,
                    Success = confirmed,
                    State = decision switch
                    {
                        AdminOutcome.Succeeded => "succeeded",
                        AdminOutcome.Accepted => "accepted",
                        AdminOutcome.Failed => "failed",
                        _ => receipt.State == "indeterminate" ? "indeterminate" : "pending",
                    },
                    Message = decision switch
                    {
                        AdminOutcome.Succeeded => "Operation confirmed.",
                        AdminOutcome.Failed when receipt.ErrorCode == "Deferred" => "Operation deferred.",
                        AdminOutcome.Failed when receipt.ErrorCode == "NotFound" => "Resource not found.",
                        AdminOutcome.Failed => "Operation failed.",
                        _ => $"Awaiting audit evidence for operation {result.OperationId}.",
                    },
                    ErrorCode = AdminProblems.Reason(receipt.ErrorCode),
                });
            }

            return result with { Outcome = decision, Value = value };
        }
        catch (OperationCanceledException)
        {
            return result with { Outcome = ct.IsCancellationRequested ? AdminOutcome.Cancelled : AdminOutcome.Timeout };
        }
        catch (UnauthorizedAccessException)
        {
            return result with { Outcome = AdminOutcome.Denied, Status = 401 };
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        {
            return result with { Outcome = AdminOutcome.Malformed };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            bool timedOut = ex is TimeoutException || ex.GetType().FullName == "Polly.Timeout.TimeoutRejectedException";
            return result with { Outcome = timedOut ? AdminOutcome.Timeout : AdminOutcome.Unavailable, Retryable = !mutation };
        }
    }

    private sealed record Snapshot(string TenantId, string Domain, string AggregateId, long SequenceNumber,
        DateTimeOffset Timestamp, string? StateJson = null, AdminRedactedContent? State = null);

    private static async Task<T?> ReadValueAsync<T>(HttpContent content, CancellationToken ct)
    {
        if (typeof(T) == typeof(AggregateStateSnapshot))
        {
            Snapshot snapshot = await content.ReadFromJsonAsync<Snapshot>(Strict, ct).ConfigureAwait(false) ?? throw new JsonException();
            if ((snapshot.State is null) == (snapshot.StateJson is null))
            {
                throw new JsonException();
            }

            return (T)(object)(snapshot.State is null
                ? new AggregateStateSnapshot(snapshot.TenantId, snapshot.Domain, snapshot.AggregateId, snapshot.SequenceNumber, snapshot.Timestamp, snapshot.StateJson!)
                : AggregateStateSnapshot.WithRedactedState(snapshot.TenantId, snapshot.Domain, snapshot.AggregateId, snapshot.SequenceNumber, snapshot.Timestamp, snapshot.State));
        }

        bool strict = typeof(T) == typeof(AdminAuditDetail) || typeof(T) == typeof(IReadOnlyList<BackupJob>)
            || typeof(T) == typeof(IReadOnlyList<CompactionJob>) || typeof(T) == typeof(RestoredBackupAdmissionResult)
            || typeof(T) == typeof(CryptoShreddingWorkflowDecision);
        return await content.ReadFromJsonAsync<T>(strict ? Strict : Json, ct).ConfigureAwait(false);
    }

    private static bool Valid<T>(T value) => value switch
    {
        IReadOnlyList<BackupJob> backups => backups.All(b => b is not null && AdminInput.Text(b.BackupId) && Enum.IsDefined(b.Status)),
        IReadOnlyList<CompactionJob> jobs => jobs.All(j => j is not null && AdminInput.Text(j.OperationId) && Enum.IsDefined(j.Status)),
        RestoredBackupAdmissionResult admission => Enum.IsDefined(admission.State) && Enum.IsDefined(admission.NextAction)
            && AdminInput.Identifier(admission.AdmissionId) && AdminInput.Tenant(admission.TenantId),
        CryptoShreddingWorkflowDecision workflow => Enum.IsDefined(workflow.State) && Enum.IsDefined(workflow.NextAction)
            && AdminInput.Identifier(workflow.Identity?.WorkflowId),
        DaprSidecarInfo sidecar => Enum.IsDefined(sidecar.RemoteMetadataStatus),
        TenantDetail tenant => Enum.IsDefined(tenant.Status),
        IReadOnlyList<TenantSummary> tenants => tenants.All(t => t is not null && Enum.IsDefined(t.Status)),
        SystemHealthReport report => Enum.IsDefined(report.OverallStatus) && Valid(report.DaprComponents)
            && Enum.IsDefined(report.TotalEventCountStatus) && Enum.IsDefined(report.EventsPerSecondStatus)
            && Enum.IsDefined(report.ErrorPercentageStatus) && Enum.IsDefined(report.InventorySourceStatus)
            && Enum.IsDefined(report.LocalSidecarMetadataStatus),
        IReadOnlyList<DaprComponentHealth> components => components.All(c => c is not null && Enum.IsDefined(c.Status)
            && Enum.IsDefined(c.Source) && Enum.IsDefined(c.HealthEvidenceSource)),
        IReadOnlyList<object> items => items.All(item => item is not null),
        _ => true,
    };

    private static string? Header(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out IEnumerable<string>? values) && values.Take(2).ToArray() is [string value]
            && AdminInput.Identifier(value))
        {
            return value;
        }

        return null;
    }

    private static AdminResult<T> Audit<T>(AdminResult<T> result, T value, AdminAuditDetail detail, (string Name, object? Value)[] parameters)
    {
        if (!AdminInput.Identifier(detail.OperationId) || !MessageIdGrammar.IsValid(detail.AuditId, 2)
            || !AdminInput.Identifier(detail.CorrelationId) || !Enum.IsDefined(detail.State)
            || parameters.Any(p => p.Name switch
            {
                "auditId" => !Equals(p.Value, detail.AuditId),
                "operationId" => !Equals(p.Value, detail.OperationId),
                "tenantId" => p.Value is string tenant && !string.Equals(tenant, detail.TenantId, StringComparison.OrdinalIgnoreCase),
                _ => false,
            }) || detail.History is not { Count: > 0 } || detail.History[^1]?.ToState != detail.State)
        {
            return result with { Outcome = AdminOutcome.Malformed };
        }

        AdminOutcome outcome = detail.State switch
        {
            AdminAuditState.Accepted => AdminOutcome.Accepted,
            AdminAuditState.Pending or AdminAuditState.Indeterminate => AdminOutcome.EvidencePending,
            AdminAuditState.Succeeded when detail.CompletedAtUtc is not null
                && detail.ReasonCode is AdminAuditReasonCodes.Completed or AdminAuditReasonCodes.ReconciledSucceeded => AdminOutcome.Succeeded,
            AdminAuditState.Succeeded => AdminOutcome.EvidencePending,
            _ => AdminOutcome.Failed,
        };
        return result with { Value = value, Outcome = outcome, AuditId = detail.AuditId, OperationId = detail.OperationId, CorrelationId = detail.CorrelationId };
    }
}
