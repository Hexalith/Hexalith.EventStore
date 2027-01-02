using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Opts a trusted host into the authenticated, private-intent-free single-target Durable Task verifier endpoint.</summary>
public static class DurableTaskTargetVerificationExtensions
{
    /// <summary>The v1 POST route for private single-target verification of a pending Durable Task step.</summary>
    public const string TargetVerifyPath = "/internal/durable-tasks/v1/steps/verify-target";

    /// <summary>The receiver settings for the verifier workload assertion audience and caller allow-list.</summary>
    public const string WorkloadSection = "Authentication:DurableTaskTargetVerification";

    private const string Scheme = "EventStoreDurableTaskTargetVerification";
    private const string Operation = EventStoreWorkloadOperations.DurableTaskTargetVerify;

    /// <summary>Registers the dedicated target-verification operation policy and shared workload assertion verifier, including its Dapr channel check.</summary>
    /// <param name="services">The host services.</param>
    /// <returns>The services. The host also registers its <see cref="DurableTaskAdmission"/>.</returns>
    public static IServiceCollection AddDurableTaskTargetVerification(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddAuthentication().AddEventStoreWorkloadScheme(Scheme, WorkloadSection);
        return services.AddEventStoreWorkloadPolicies(Scheme, [Operation]);
    }

    /// <summary>Maps the opt-in single-target verification endpoint with the exact trusted host callbacks supplied by the host.</summary>
    /// <param name="endpoints">The host endpoints.</param>
    /// <param name="grants">The distinct verifier workload, operation, step and target-domain grants.</param>
    /// <returns>The endpoint builder.</returns>
    /// <remarks>This endpoint never serializes private workflow intent, delegation provenance, lease owner secrets, or prior receipts, and returns an empty HTTP 404 with <c>Cache-Control: no-store</c> on every refusal.</remarks>
    public static RouteHandlerBuilder MapDurableTaskTargetVerification(
        this IEndpointRouteBuilder endpoints,
        params DurableTaskTargetVerificationGrant[] grants)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(grants);
        foreach (DurableTaskTargetVerificationGrant grant in grants)
        {
            ArgumentNullException.ThrowIfNull(grant);
            ArgumentException.ThrowIfNullOrWhiteSpace(grant.CallerWorkload);
            ArgumentException.ThrowIfNullOrWhiteSpace(grant.AdmissionOperation);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(grant.StepNumber);
            ArgumentException.ThrowIfNullOrWhiteSpace(grant.TargetDomain);
            ArgumentNullException.ThrowIfNull(grant.VerifyTargetAsync);
            if (grant.ClockSkewSafetyMargin < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(grants), "The clock-skew safety margin cannot be negative.");
            }
        }

        var registered = grants.ToDictionary(static grant => (grant.CallerWorkload, grant.AdmissionOperation, grant.StepNumber, grant.TargetDomain));
        return endpoints.MapPost(TargetVerifyPath, VerifyAsync)
            .RequireAuthorization(EventStoreWorkloadAuthenticationDefaults.OperationPolicy(Scheme, Operation));

        async Task<IResult> VerifyAsync(
            HttpContext context,
            DurableTaskAdmission admission,
            CancellationToken cancellationToken)
        {
            context.Response.Headers.CacheControl = "no-store";
            AuthenticateResult authenticated = await context.AuthenticateAsync(Scheme).ConfigureAwait(false);
            if (!authenticated.Succeeded || authenticated.Principal is not { } principal
                || !principal.HasClaim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, Operation)
                || !TryReadSingleClaim(principal, EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, out string? workload)
                || !TryReadSingleClaim(principal, EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, out string? tenant)
                || !context.Request.HasJsonContentType())
            {
                return Results.NotFound();
            }

            DurableTaskTargetVerificationRequest? request;
            try
            {
                request = await context.Request
                    .ReadFromJsonAsync<DurableTaskTargetVerificationRequest>(cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or BadHttpRequestException)
            {
                return Results.NotFound();
            }

            if (request is null
                || string.IsNullOrWhiteSpace(request.TenantId)
                || !string.Equals(request.TenantId, tenant, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(request.TaskId)
                || string.IsNullOrWhiteSpace(request.StepKey)
                || string.IsNullOrWhiteSpace(request.AdmissionOperation)
                || string.IsNullOrWhiteSpace(request.TargetDomain)
                || !DurableTaskEffectStep.TryParseKey(request.TaskId, request.StepKey, out int stepNumber)
                || !registered.TryGetValue((workload!, request.AdmissionOperation, stepNumber, request.TargetDomain), out DurableTaskTargetVerificationGrant? grant))
            {
                return Results.NotFound();
            }

            DurableTaskTargetVerificationResult result = await admission
                .VerifyPendingStepTargetAsync(request, grant.VerifyTargetAsync, grant.ClockSkewSafetyMargin, cancellationToken)
                .ConfigureAwait(false);
            return result.Matched ? Results.Ok(result) : Results.NotFound();
        }
    }

    private static bool TryReadSingleClaim(ClaimsPrincipal principal, string claimType, out string? value)
    {
        value = null;
        foreach (Claim claim in principal.FindAll(claimType))
        {
            if (value is not null || string.IsNullOrWhiteSpace(claim.Value))
            {
                value = null;
                return false;
            }

            value = claim.Value;
        }

        return value is not null;
    }
}
