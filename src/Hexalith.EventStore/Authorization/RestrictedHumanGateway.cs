using System.Text.Json;

using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Hexalith.EventStore.Authorization;

/// <summary>
/// Optional restriction on the entire public human bearer scheme of a dedicated gateway.
/// The host supplies a protected, subject-specific enrollment id and current signed grant policy.
/// Existing controller, tenant, catalog and admission checks still apply.
/// </summary>
public sealed class RestrictedHumanGateway
{
    private readonly string _tenant;
    private readonly string _subject;
    private readonly Func<JsonWebToken, CancellationToken, Task<bool>> _current;
    private readonly Func<string, string, string, string, JsonElement, bool> _command;
    private readonly Func<string, string, string, bool> _address;
    private readonly HashSet<(string Domain, string Aggregate)> _streams;

    /// <summary>Creates a single immutable enrollment. Never reuse an id across subjects or approvals.</summary>
    public RestrictedHumanGateway(Guid enrollment, string tenant, string subject,
        Func<JsonWebToken, CancellationToken, Task<bool>> current,
        Func<string, string, string, string, JsonElement, bool> command,
        Func<string, string, string, bool> address,
        IEnumerable<(string Domain, string Aggregate)> streams)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentNullException.ThrowIfNull(streams);
        if (enrollment == Guid.Empty) throw new ArgumentException("Missing enrollment.", nameof(enrollment));
        Enrollment = enrollment;
        _tenant = tenant;
        _subject = subject;
        _current = current ?? throw new ArgumentNullException(nameof(current));
        _command = command ?? throw new ArgumentNullException(nameof(command));
        _address = address ?? throw new ArgumentNullException(nameof(address));
        _streams = [.. streams];
    }

    private RestrictedGatewayObservation? _observation;

    /// <summary>
    /// Opts a dedicated host into one bounded start. Use only a protected run selection and an
    /// independent operator authenticator that verifies the current authorization on every read.
    /// </summary>
    public RestrictedGatewayObservation EnableObservation(RestrictedGatewayRun run, int start,
        IEnumerable<RestrictedGatewayCase> cases, IActorProxyFactory actors)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(actors);
        var selection = new RestrictedGatewayObservation(this, run, start, cases,
            [.. _streams.Select(s => new AggregateIdentity(_tenant, s.Domain, s.Aggregate).ActorId)], actors);
        if (Interlocked.CompareExchange(ref _observation, selection, null) is not null)
            throw new InvalidOperationException("Observation already selected.");
        run.Begin(start, Enrollment, _subject, selection);
        return selection;
    }

    /// <summary>Protected enrollment of the current start.</summary>
    internal Guid Enrollment { get; }

    /// <summary>Constrain the default human bearer after normal signature and provenance validation.</summary>
    public void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.PostConfigure<CommandStatusOptions>(options => options.RestrictedArchives = true);
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            if (options.EventsType is not null || options.ForwardDefaultSelector is not null
                || options.ForwardAuthenticate is not null || options.ForwardDefault is not null)
                throw new InvalidOperationException("Restricted human authentication requires a dedicated scheme.");

            options.SaveToken = false;
            options.IncludeErrorDetails = false;
            var validate = options.Events.OnTokenValidated;
            if (validate != HumanClaimsNormalization.OnHumanTokenValidatedAsync && options.TokenValidationParameters.ValidIssuer is not null)
                throw new InvalidOperationException("Restricted access requires shared human validation.");
            options.Events.OnTokenValidated = async context =>
            {
                await validate(context).ConfigureAwait(false);
                if (context.Result is not null || !await AuthorizeAsync(context).ConfigureAwait(false))
                {
                    context.Fail("Restricted human access denied.");
                    return;
                }

                context.HttpContext.Features.Set(this);
            };
            JwtBearerAuthenticationContract.RegisterHumanPolicy(options, "restricted-human");
        });
    }

    internal async Task<bool> AuthorizeAsync(TokenValidatedContext context)
    {
        var http = context.HttpContext;
        var action = http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.MethodInfo;
        if (action is null || (action != typeof(CommandsController).GetMethod(nameof(CommandsController.Submit))
            && action != typeof(CommandStatusController).GetMethod(nameof(CommandStatusController.GetStatus))
            && action != typeof(StreamsController).GetMethod(nameof(StreamsController.ReadStreamAsync)))
            || context.SecurityToken is not JsonWebToken token || context.Principal is not { } principal
            || principal.Identities.Count() != 1 || http.Request.Headers.ContainsKey("X-Hexalith-Scope")
            || http.Request.Headers.ContainsKey("X-Hexalith-Surface")
            || principal.FindAll("eventstore:surface").Select(c => c.Value).ToArray() is not ["ui"])
            return false;

        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(principal);
        if (!authority.IsValid || !authority.IsHumanBearer || authority.IsGlobalAdministrator
            || authority.Subject != _subject || !authority.DirectTenants.SetEquals([_tenant])
            || !authority.Tenants.SetEquals([_tenant]) || !authority.HasDomainRestriction || !authority.HasPermissionRestriction)
            return false;

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            return await _current(token, timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false)
                && token.ValidFrom <= DateTime.UtcNow && token.ValidTo > DateTime.UtcNow;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal bool Allows(SubmitCommandRequest request) =>
        request.Tenant == _tenant && request.Extensions is null
        && _address(request.Domain, request.AggregateId, request.CommandType)
        && _command(request.Tenant, request.Domain, request.AggregateId, request.CommandType, request.Payload);

    internal bool Allows(StreamReadRequest request) =>
        request.Tenant == _tenant && !string.IsNullOrWhiteSpace(request.AggregateId)
        && request is { Checkpoint: null, ContinuationToken: null, ProjectionName: null, RequireNativeProof: false }
        && _streams.Contains((request.Domain, request.AggregateId));

    internal async Task<CommandStatusOwnership?> CorrespondingAsync(ICommandArchiveStore archive, string tenant,
        string messageId, CancellationToken cancellationToken, CommandStatusOwnership? expected = null, byte[]? payload = null)
    {
        if (tenant != _tenant) return null;
        try
        {
            var owner = await archive.ReadStatusOwnershipAsync(tenant, messageId, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (owner is null || expected is not null && owner != expected || !owner.Authorizes(Enrollment, tenant, messageId)
                || !_address(owner.Domain, owner.AggregateId, owner.CommandType)) return null;

            var accepted = await archive.ReadOwnedCommandAsync(owner, cancellationToken).ConfigureAwait(false);
            if (accepted is null || CurrentBindingGuard.RequiresConditionalOwner(accepted.CommandType, accepted.Payload, accepted.Extensions)
                || payload is not null && !accepted.Payload.AsSpan().SequenceEqual(payload)
                || owner != CommandStatusOwnership.Create(accepted, tenant, messageId, owner.ExpiresAt, owner.ArchiveId))
                return null;

            using var document = JsonDocument.Parse(accepted.Payload);
            if (!_command(tenant, accepted.Domain, accepted.AggregateId, accepted.CommandType, document.RootElement)
                || owner != await archive.ReadStatusOwnershipAsync(tenant, messageId, cancellationToken).ConfigureAwait(false)
                || owner.ExpiresAt <= DateTimeOffset.UtcNow) return null;
            cancellationToken.ThrowIfCancellationRequested();
            return owner;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            if (RestrictedGatewayCounters.Current is { } counters) counters.Unavailable = true;
            return null;
        }
    }
}
