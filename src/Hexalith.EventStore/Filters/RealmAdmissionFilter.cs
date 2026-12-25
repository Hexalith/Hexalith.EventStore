using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Hexalith.EventStore.Filters;

/// <summary>Enforces live membership on public MVC actions. Only submission endpoints interpret the synthetic scope.</summary>
internal sealed class RealmAdmissionFilter(RealmAdmission admission) : IActionFilter
{
    /// <inheritdoc/>
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var user = context.HttpContext.User;
        if (!EventStoreHttpHostSecurityExtensions.IsHuman(user)) return;
        if (!admission.Admitted(user) || RealmAdmission.IsSynthetic(user)
            && (context.Controller is not (CommandsController or QueriesController)
                || context.ActionDescriptor.RouteValues["action"] != "Submit"))
            context.Result = new ForbidResult();
    }

    /// <inheritdoc/>
    public void OnActionExecuted(ActionExecutedContext context) { }
}
