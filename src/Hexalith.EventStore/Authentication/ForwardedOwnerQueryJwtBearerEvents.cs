using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Hexalith.EventStore.Authentication;

/// <summary>
/// Prefetches OIDC metadata and records bounded denial telemetry for the forwarded-human owner-query bearer scheme.
/// </summary>
internal sealed class ForwardedOwnerQueryJwtBearerEvents(ILogger<ForwardedOwnerQueryJwtBearerEvents> logger) : JwtBearerEvents
{
    /// <inheritdoc />
    public override async Task MessageReceived(MessageReceivedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ForwardedOwnerQueryCaller.HasBearerToken(context.Request))
        {
            return;
        }

        if (context.Options.ConfigurationManager is { } manager)
        {
            try
            {
                // Fetch before Wilson handles BaseConfigurationManager: its last-known-good fallback can
                // otherwise turn an unavailable authority into a misleading signature failure.
                _ = await manager.GetConfigurationAsync(context.HttpContext.RequestAborted).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException
                || !context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                WorkloadAuthenticationTelemetry.RecordDenial(
                    logger,
                    context.HttpContext,
                    context.Scheme.Name,
                    WorkloadAuthenticationReasons.VerifierUnavailable,
                    StatusCodes.Status503ServiceUnavailable);
                context.Fail(new WorkloadAuthenticationException(
                    WorkloadAuthenticationReasons.VerifierUnavailable,
                    exception));
            }
        }
    }

    /// <inheritdoc />
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        await HumanClaimsNormalization.OnForwardedTokenValidatedAsync(context).ConfigureAwait(false);
        if (context.Result?.Failure is not null)
        {
            WorkloadAuthenticationTelemetry.RecordDenial(
                logger,
                context.HttpContext,
                context.Scheme.Name,
                WorkloadAuthenticationReasons.AssertionInvalid,
                StatusCodes.Status403Forbidden);
        }
    }

    /// <inheritdoc />
    public override Task AuthenticationFailed(AuthenticationFailedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string reason = WorkloadAssertionEvaluator.ClassifyFailure(context.Exception);
        int statusCode = reason == WorkloadAuthenticationReasons.VerifierUnavailable
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status403Forbidden;
        WorkloadAuthenticationTelemetry.RecordDenial(
            logger,
            context.HttpContext,
            context.Scheme.Name,
            reason,
            statusCode);
        context.Fail(new WorkloadAuthenticationException(reason, context.Exception));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task Challenge(JwtBearerChallengeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.HandleResponse();
        string reason = context.AuthenticateFailure is null
            ? WorkloadAuthenticationReasons.AssertionMissing
            : WorkloadAssertionEvaluator.ClassifyFailure(context.AuthenticateFailure);
        int statusCode = reason == WorkloadAuthenticationReasons.VerifierUnavailable
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status403Forbidden;
        context.Response.StatusCode = statusCode;
        WorkloadAuthenticationTelemetry.RecordDenial(logger, context.HttpContext, context.Scheme.Name, reason, statusCode);
        return Task.CompletedTask;
    }
}
