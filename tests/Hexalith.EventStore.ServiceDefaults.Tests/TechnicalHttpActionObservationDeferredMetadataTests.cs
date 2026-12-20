using System.Reflection;

using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests;

/// <summary>Verifies that HTTP 501 response-metadata exemption is restricted to marked deferred actions with typed ProblemDetails.</summary>
public sealed class TechnicalHttpActionObservationDeferredMetadataTests
{
    [Fact]
    public void UnmarkedActionWithString501IsRejected()
        => Qualifies(nameof(DeferredObservationTestController.UnmarkedString501)).ShouldBeFalse();

    [Fact]
    public void UnmarkedActionWithProblemDetails501IsRejected()
        => Qualifies(nameof(DeferredObservationTestController.UnmarkedProblem501)).ShouldBeFalse();

    [Fact]
    public void DeferredActionWithString501IsRejected()
        => Qualifies(nameof(DeferredObservationTestController.DeferredString501)).ShouldBeFalse();

    [Fact]
    public void DeferredActionWithProblemDetails501IsAccepted()
        => Qualifies(nameof(DeferredObservationTestController.DeferredProblem501)).ShouldBeTrue();

    [Fact]
    public void OrdinaryActionWithTyped200IsAccepted()
        => Qualifies(nameof(DeferredObservationTestController.OrdinaryOk)).ShouldBeTrue();

    private static bool Qualifies(string methodName)
    {
        MethodInfo method = typeof(DeferredObservationTestController).GetMethod(methodName)!;
        ControllerActionDescriptor descriptor = new()
        {
            ControllerTypeInfo = typeof(DeferredObservationTestController).GetTypeInfo(),
            MethodInfo = method,
        };
        ProducesResponseTypeAttribute[] responses = method.GetCustomAttributes<ProducesResponseTypeAttribute>().ToArray();
        return TechnicalHttpActionObservation.HasQualifiedResponseMetadata(descriptor, responses);
    }
}
