using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

public sealed class AdminMutationAuditInventoryTests {
    [Fact]
    public void EveryCompiledAdminControllerAction_IsClassifiedExactlyOnceInAuditCatalog() {
        using var host = new AdminTestHost();
        EndpointDataSource endpointDataSource = host.GetService<EndpointDataSource>();

        (RouteEndpoint Endpoint, ControllerActionDescriptor Action)[] actualActions = endpointDataSource.Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (Endpoint: endpoint, Action: endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(item => item.Action?.ControllerTypeInfo.Assembly == typeof(AdminStreamsController).Assembly)
            .Select(item => (item.Endpoint, item.Action!))
            .ToArray();

        string[] actualKeys = actualActions
            .Select(item => $"{item.Action.ControllerTypeInfo.Name}.{item.Action.MethodInfo.Name}")
            .OrderBy(static k => k, StringComparer.Ordinal)
            .ToArray();

        string[] catalogKeys = AdminMutationAuditCatalog.HttpControllerEntries
            .Select(entry => $"{entry.ControllerType}.{entry.ControllerAction}")
            .OrderBy(static k => k, StringComparer.Ordinal)
            .ToArray();

        actualKeys.ShouldBe(catalogKeys, "Every compiled Admin.Server action must appear exactly once in AdminMutationAuditCatalog.");

        foreach ((RouteEndpoint endpoint, ControllerActionDescriptor action) in actualActions) {
            AdminMutationAuditCatalog.TryGetByControllerAction(
                action.ControllerTypeInfo.Name,
                action.MethodInfo.Name,
                out AdminMutationAuditCatalogEntry? entry).ShouldBeTrue();
            entry.ShouldNotBeNull();

            string httpMethod = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Single();
            entry.HttpMethod.ShouldBe(httpMethod, entry.ActionName);

            bool hasDeferredAttr = action.MethodInfo.IsDefined(typeof(EventStoreDeferredHttpActionAttribute), inherit: false);
            if (hasDeferredAttr) {
                entry.OperationKind.ShouldBe(AdminAuditOperationKind.Deferred501, entry.ActionName);
                DeferredCapabilityCatalog.AlwaysDeferredServerEndpoints
                    .ShouldContain(d => d.ControllerAction == $"{action.ControllerTypeInfo.Name}.{action.MethodInfo.Name}");
            }
            else if (entry.OperationKind == AdminAuditOperationKind.Deferred501) {
                throw new InvalidOperationException($"Catalog marks {entry.ActionName} as Deferred501 without [EventStoreDeferredHttpAction].");
            }

            if (httpMethod is "PUT" or "DELETE" or "PATCH") {
                entry.OperationKind.ShouldBe(AdminAuditOperationKind.StateMutating, entry.ActionName);
            }

            if (httpMethod == "GET") {
                entry.OperationKind.ShouldBe(AdminAuditOperationKind.ReadOnly, entry.ActionName);
            }

            if (httpMethod == "POST" && entry.OperationKind == AdminAuditOperationKind.ReadOnly) {
                (string Controller, string Action)[] allowedReadOnlyPosts = [
                    ("AdminStreamsController", "SandboxCommandAsync"),
                    ("AdminBackupsController", "ExportStream"),
                ];
                allowedReadOnlyPosts.ShouldContain(
                    (action.ControllerTypeInfo.Name, action.MethodInfo.Name),
                    $"Unexpected ReadOnly POST action '{action.ControllerTypeInfo.Name}.{action.MethodInfo.Name}'.");
            }

            string normalizedActualRoute = "/" + string.Join(
                '/',
                endpoint.RoutePattern.PathSegments.Select(static segment =>
                    string.Concat(segment.Parts.Select(static part => part switch {
                        Microsoft.AspNetCore.Routing.Patterns.RoutePatternLiteralPart literal => literal.Content,
                        Microsoft.AspNetCore.Routing.Patterns.RoutePatternParameterPart parameter => $"{{{parameter.Name}}}",
                        _ => string.Empty,
                    }))));
            entry.RouteTemplate.ShouldBe(normalizedActualRoute, entry.ActionName);
        }
    }

    [Fact]
    public void NonHttpBackgroundContinuationsAndDeferredSettings_AreExplicitlyClassified() {
        AdminMutationAuditCatalog.TryGetByActionName("consistency.check.background-scan", out AdminMutationAuditCatalogEntry? scan).ShouldBeTrue();
        scan!.OperationKind.ShouldBe(AdminAuditOperationKind.BackgroundContinuation);

        AdminMutationAuditCatalog.TryGetByActionName("audit.reconciliation.background", out AdminMutationAuditCatalogEntry? reconciler).ShouldBeTrue();
        reconciler!.OperationKind.ShouldBe(AdminAuditOperationKind.BackgroundContinuation);

        AdminMutationAuditCatalog.TryGetByActionName("health.history.collector", out AdminMutationAuditCatalogEntry? healthCollector).ShouldBeTrue();
        healthCollector!.OperationKind.ShouldBe(AdminAuditOperationKind.BackgroundSystem);

        AdminMutationAuditCatalog.TryGetByActionName("settings.dashboard.update", out AdminMutationAuditCatalogEntry? settings).ShouldBeTrue();
        settings!.OperationKind.ShouldBe(AdminAuditOperationKind.DeferredNoServerRoute);
    }
}
