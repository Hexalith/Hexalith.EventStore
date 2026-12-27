using Hexalith.EventStore.Admin.Abstractions.Audit;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Asynchronous <see cref="IActionResult"/> emitted by <see cref="ApiBehaviorOptions.InvalidModelStateResponseFactory"/>
/// for state-mutating Admin actions so bounded validation denial audits are persisted asynchronously without
/// blocking ASP.NET Core thread-pool threads.
/// </summary>
internal sealed class AdminAuditDeniedBadRequestResult(
    string controllerType,
    string controllerAction,
    string? validatedAuthorizedTenantId) : IActionResult {
    /// <inheritdoc/>
    public async Task ExecuteResultAsync(ActionContext context) {
        ArgumentNullException.ThrowIfNull(context);
        IAdminMutationAuditCoordinator? coordinator = context.HttpContext.RequestServices?
            .GetService<IAdminMutationAuditCoordinator>();
        if (coordinator is not null) {
            await coordinator.RecordDenialAsync(
                context.HttpContext,
                controllerType,
                controllerAction,
                StatusCodes.Status400BadRequest,
                AdminAuditReasonCodes.ValidationFailed,
                validatedAuthorizedTenantId,
                context.HttpContext.RequestAborted).ConfigureAwait(false);
        }

        ObjectResult badRequest = AdminAuditHttpResultFactory.CreateBadRequestResult(
            context.HttpContext,
            "One or more request parameters are invalid.");
        await badRequest.ExecuteResultAsync(context).ConfigureAwait(false);
    }
}
