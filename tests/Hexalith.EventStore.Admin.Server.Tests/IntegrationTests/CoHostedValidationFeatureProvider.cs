using System.Reflection;

using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

/// <summary>
/// Registers <see cref="CoHostedValidationTestController"/> explicitly into MVC for a single test host.
/// </summary>
internal sealed class CoHostedValidationFeatureProvider : IApplicationFeatureProvider<ControllerFeature> {
    /// <inheritdoc/>
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) {
        ArgumentNullException.ThrowIfNull(feature);
        TypeInfo controllerType = typeof(CoHostedValidationTestController).GetTypeInfo();
        if (!feature.Controllers.Contains(controllerType)) {
            feature.Controllers.Add(controllerType);
        }
    }
}
