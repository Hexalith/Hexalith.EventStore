using System.Security.Claims;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Server.Projections;

using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

public sealed partial class AdminProjectionRebuildController
{
    /// <summary>Publishes the first selected owner at the exact ordinary checkpoint, without activation.</summary>
    [HttpPost("{tenantId}/source-guard/{domain}/{aggregateId}/{projectionName}/publish-first-owner")]
    [ProducesResponseType(typeof(ProjectionSourceGuardQualificationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> PublishFirstOwnerAsync(string tenantId, string domain, string aggregateId, string projectionName,
        [FromBody] ProjectionSourceGuardQualificationRequestBody? body, CancellationToken cancellationToken)
        => MaintainSourceGuardAsync(tenantId, domain, aggregateId, projectionName, body, false, cancellationToken, publishFirstOwner: true);

    /// <summary>Qualifies the existing same-C source/model binding without enabling guarded delivery.</summary>
    [HttpPost("{tenantId}/source-guard/{domain}/{aggregateId}/{projectionName}/qualify")]
    [ProducesResponseType(typeof(ProjectionSourceGuardQualificationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> QualifySourceGuardAsync(string tenantId, string domain, string aggregateId, string projectionName,
        [FromBody] ProjectionSourceGuardQualificationRequestBody? body, CancellationToken cancellationToken)
        => MaintainSourceGuardAsync(tenantId, domain, aggregateId, projectionName, body, false, cancellationToken);

    /// <summary>Explicitly admits only an inventoried qualified scope using first-write/CAS maintenance authority.</summary>
    [HttpPost("{tenantId}/source-guard/{domain}/{aggregateId}/{projectionName}/activate")]
    [ProducesResponseType(typeof(ProjectionSourceGuardQualificationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> ActivateSourceGuardAsync(string tenantId, string domain, string aggregateId, string projectionName,
        [FromBody] ProjectionSourceGuardQualificationRequestBody? body, CancellationToken cancellationToken)
        => MaintainSourceGuardAsync(tenantId, domain, aggregateId, projectionName, body, true, cancellationToken);

    private async Task<IActionResult> MaintainSourceGuardAsync(string tenantId, string domain, string aggregateId, string projectionName,
        ProjectionSourceGuardQualificationRequestBody? body, bool activate, CancellationToken cancellationToken, bool publishFirstOwner = false)
    {
        IActionResult? denied = EnsureGlobalAdministrator();
        if (denied is not null) return denied;
        string? operatorId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(operatorId))
            return ProblemWithReason(403, "Forbidden", "An attributable operator identity is required.", StreamReplayReasonCodes.ForbiddenRole);
        AggregateIdentity identity;
        ProjectionSourceGuardMaintenance maintenance;
        try
        {
            identity = new(tenantId, domain, aggregateId);
            _ = CreateScope(tenantId, domain);
            ProjectionKeySegments.Validate(projectionName, nameof(projectionName));
            if (body is null || publishFirstOwner && (body.ExpectedHead <= 0 || string.IsNullOrWhiteSpace(body.ExpectedIncarnation)
                || body.ExpectedPreviousIncarnation is not null)) throw new ArgumentException("Maintenance attestations are required.");
            maintenance = new(operatorId, body.CutoverCommit, body.BackupReference, body.SpecSha256,
                body.TrafficStopped, body.BackupRestoreVerified, body.DowngradeProhibited, body.WriterInventory);
            if (!maintenance.IsValid) throw new ArgumentException("Maintenance attestations are incomplete.");
        }
        catch (ArgumentException)
        {
            return ProblemWithReason(400, "Bad Request", "Exact scope and complete maintenance attestations are required.", StreamReplayReasonCodes.MissingRequiredField);
        }
        IServiceProvider services = serviceProvider ?? HttpContext.RequestServices;
        ProjectionSourceGuardQualification? qualification = services.GetService<ProjectionSourceGuardQualification>();
        if (qualification is null)
            return ProblemWithReason(503, "Service Unavailable", "Source guard maintenance is unavailable.", StreamReplayReasonCodes.ServiceUnavailable);
        ProjectionSourceGuardQualificationResult result = publishFirstOwner
            ? await qualification.PublishFirstOwnerAsync(identity, projectionName, body.ExpectedHead, body.ExpectedIncarnation,
                maintenance, cancellationToken).ConfigureAwait(false)
            : await qualification.QualifyAsync(identity, projectionName, body.ExpectedHead, body.ExpectedIncarnation,
                maintenance, activate, body.ExpectedPreviousIncarnation, cancellationToken).ConfigureAwait(false);
        if (result.Qualified || result.ReasonCode is "empty_no_work" or "owner_published")
            return Ok(new ProjectionSourceGuardQualificationResponse(result.Qualified, result.Activated, result.ReasonCode, result.PreservedSequence));
        return ProblemWithReason(result.ReasonCode == "delivery_state_unavailable" ? 503 : 409,
            "Source guard maintenance incomplete", "The inventoried source and selected model could not be qualified.", result.ReasonCode);
    }
}
