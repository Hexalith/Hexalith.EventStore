using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Hexalith.EventStore.Controllers;

/// <summary>Refuses an authorized delivery to the retired callback before reading or binding its body.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RetiredProjectionNotificationAttribute : Attribute, IResourceFilter
{
    /// <inheritdoc />
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Result = new EmptyResult();
    }

    /// <inheritdoc />
    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
