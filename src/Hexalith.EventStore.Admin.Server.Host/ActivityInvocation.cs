using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Server.Host.Middleware;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.Admin.Server.Host;

/// <summary>Two fixed service invocations with separate human and workload credentials.</summary>
internal sealed class ActivityInvocation(
    [FromKeyedServices(ActivityInvocation.ClientKey)] HttpClient client, TimeProvider time) : IHealthCheck
{
    /// <summary>Dedicated transport outside the service-discovery and retry pipelines.</summary>
    internal const string ClientKey = "eventstore-admin-local-sidecar";
    private const int MaximumBytes = 128 * 1024;
    private static readonly JsonSerializerOptions StrictJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            if (client.BaseAddress is null)
            {
                return HealthCheckResult.Unhealthy();
            }

            using var call = new HttpRequestMessage(HttpMethod.Get, "ready");
            using HttpResponseMessage response = await client.SendAsync(call, HttpCompletionOption.ResponseHeadersRead,
                deadline.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                await response.Content.LoadIntoBufferAsync(1, deadline.Token).ConfigureAwait(false);
                if (response.Content.Headers.ContentLength == 0 && !deadline.IsCancellationRequested)
                {
                    return HealthCheckResult.Healthy();
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The public probe exposes only the resulting status.
        }

        return HealthCheckResult.Unhealthy();
    }

    /// <summary>Forwards only a locally authorized selection and the validated human bearer.</summary>
    internal async Task<IResult> ReadAsync(HttpContext context)
    {
        int error = AdminActivityRequest.Admit(context, out AdminActivityRequest? request);
        if (request is null)
        {
            return Failure(context, error);
        }

        if (client.BaseAddress is null)
        {
            return Failure(context, 503);
        }

        string path = QueryHelpers.AddQueryString("streams/activity", new Dictionary<string, string?>
        {
            ["tenantId"] = request.TenantId,
            ["domain"] = request.Domain,
            ["count"] = request.Count.ToString(CultureInfo.InvariantCulture),
            ["continuationToken"] = request.ContinuationToken,
        });
        using var call = new HttpRequestMessage(HttpMethod.Get, path);
        call.Headers.Add("Authorization", context.Request.Headers.Authorization[0]);
        call.Headers.Add(CorrelationIdMiddleware.HeaderName, (string)context.Items[CorrelationIdMiddleware.HttpContextKey]!);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            using HttpResponseMessage response = await client.SendAsync(call, HttpCompletionOption.ResponseHeadersRead,
                deadline.Token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    CopyRetryAfter(response.Headers, context.Response);
                    return Failure(context, StatusCodes.Status429TooManyRequests);
                }

                return Failure(context, (int)response.StatusCode switch
                {
                    400 or 401 or 403 => (int)response.StatusCode,
                    408 or 503 or 504 => 503,
                    _ => 502,
                });
            }

            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
            {
                return Failure(context, 502);
            }

            await response.Content.LoadIntoBufferAsync(MaximumBytes, deadline.Token).ConfigureAwait(false);
            byte[] body = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
            StreamActivityPage? page = JsonSerializer.Deserialize<StreamActivityPage>(body, StrictJson);
            if (page is null || !IsValid(page, request, time.GetUtcNow()))
            {
                return Failure(context, 502);
            }

            deadline.Token.ThrowIfCancellationRequested();
            byte[] result = JsonSerializer.SerializeToUtf8Bytes(page, StrictJson);
            return result.Length <= MaximumBytes ? Results.Bytes(result, "application/json") : Failure(context, 502);
        }
        catch (Exception ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            return Failure(context, IsMalformedResponse(ex) ? 502 : 503);
        }
    }

    private void CopyRetryAfter(HttpResponseHeaders headers, HttpResponse response)
    {
        // Accept a single delay or HTTP date. Emit only a bounded delay, never raw owner headers.
        if (headers.NonValidated.TryGetValues("Retry-After", out var values) && values.Count == 1
            && RetryConditionHeaderValue.TryParse(values.Single(), out var retry))
        {
            TimeSpan? delay = retry.Delta ?? (retry.Date - time.GetUtcNow());
            if (delay is { TotalSeconds: >= 0 and <= 86_400 } safe)
            {
                response.Headers.RetryAfter = Math.Ceiling(safe.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    private static bool IsMalformedResponse(Exception error)
        => error is JsonException
            or HttpRequestException { HttpRequestError: HttpRequestError.ConfigurationLimitExceeded
                or HttpRequestError.InvalidResponse or HttpRequestError.ResponseEnded }
            or HttpIOException { HttpRequestError: HttpRequestError.InvalidResponse or HttpRequestError.ResponseEnded }
            or HttpRequestException { InnerException: HttpIOException
                { HttpRequestError: HttpRequestError.InvalidResponse or HttpRequestError.ResponseEnded } };

    private static bool IsValid(StreamActivityPage page, AdminActivityRequest request, DateTimeOffset now)
    {
        if (!page.PartialCoverage || page.TotalCount is < 0 or > 1000
            || page.Items.Count > Math.Min(page.TotalCount, request.Count)
            || page.ObservedAtUtc.Offset != TimeSpan.Zero || !page.HasValidFreshness()
            || page.ObservedAtUtc > now || now - page.ObservedAtUtc > TimeSpan.FromSeconds(2)
            || (request.ContinuationToken is null && (page.Items.Count != Math.Min(page.TotalCount, request.Count)
                || (page.ContinuationToken is null) != (page.Items.Count == page.TotalCount)))
            || (page.ContinuationToken is { } cursor && (page.Items.Count != request.Count
                || page.TotalCount <= request.Count || cursor == request.ContinuationToken
                || !AdminActivityRequest.IsCursorFormatValid(cursor))))
        {
            return false;
        }

        HashSet<(string, string)> seen = [];
        StreamActivity? previous = null;
        foreach (StreamActivity item in page.Items)
        {
            if (item is null || !item.IsValid(page.ObservedAtUtc) || !request.Includes(item.TenantId, item.Domain)
                || StreamActivityPage.AgeUpperBound(page.ObservedAtUtc, item.LastActivityUtc) < page.SourceAgeUpperBound
                || !seen.Add((item.Domain, item.AggregateId)) || (previous is not null && StreamActivity.Compare(previous, item) >= 0))
            {
                return false;
            }

            previous = item;
        }

        return true;
    }

    /// <summary>Never echoes owner diagnostics, query values or credentials.</summary>
    internal static IResult Failure(HttpContext context, int status)
        => Results.Problem(statusCode: status, extensions: new Dictionary<string, object?>
        {
            ["correlationId"] = context.Items[CorrelationIdMiddleware.HttpContextKey],
        });
}
