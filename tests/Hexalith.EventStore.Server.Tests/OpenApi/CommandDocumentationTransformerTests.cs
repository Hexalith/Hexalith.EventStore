using Hexalith.EventStore.OpenApi;

using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.OpenApi;

/// <summary>
/// Unit tests for <see cref="CommandDocumentationTransformer"/>.
/// </summary>
public sealed class CommandDocumentationTransformerTests {
    private static readonly IServiceProvider _emptyServices = new ServiceCollection().BuildServiceProvider();

    /// <summary>
    /// Verifies that GET api/v1/commands/status/{messageId} receives both mutually exclusive scope header parameters.
    /// </summary>
    [Fact]
    public async Task TransformAsync_StatusGet_AddsMutuallyExclusiveScopeHeaderParameters() {
        var transformer = new CommandDocumentationTransformer();
        var operation = new OpenApiOperation {
            Parameters = null,
            Responses = new OpenApiResponses {
                ["403"] = new OpenApiResponse { Description = "Forbidden" },
                ["404"] = new OpenApiResponse { Description = "Not Found" },
            },
        };
        OpenApiOperationTransformerContext context = CreateContext("GET", "api/v1/commands/status/{messageId}");

        await transformer.TransformAsync(operation, context, CancellationToken.None);

        _ = operation.Parameters.ShouldNotBeNull();
        operation.Parameters.Count.ShouldBe(2);

        IOpenApiParameter tenantHeader = operation.Parameters.Single(p => p.Name == "X-Hexalith-Tenant");
        tenantHeader.In.ShouldBe(ParameterLocation.Header);
        tenantHeader.Required.ShouldBeFalse();
        _ = tenantHeader.Schema.ShouldNotBeNull();
        tenantHeader.Schema.Type.ShouldBe(JsonSchemaType.String);
        _ = tenantHeader.Description.ShouldNotBeNull();
        tenantHeader.Description.ShouldContain("Mutually exclusive with X-Hexalith-Scope");
        tenantHeader.Description.ShouldContain("exactly one");

        IOpenApiParameter scopeHeader = operation.Parameters.Single(p => p.Name == "X-Hexalith-Scope");
        scopeHeader.In.ShouldBe(ParameterLocation.Header);
        scopeHeader.Required.ShouldBeFalse();
        _ = scopeHeader.Schema.ShouldNotBeNull();
        scopeHeader.Schema.Type.ShouldBe(JsonSchemaType.String);
        _ = scopeHeader.Description.ShouldNotBeNull();
        scopeHeader.Description.ShouldContain("Mutually exclusive with X-Hexalith-Tenant");
        scopeHeader.Description.ShouldContain("exactly one");
        scopeHeader.Description.ShouldContain("platform:tenants");
        scopeHeader.Description.ShouldContain("platform:global-administrators");

        operation.Responses["403"].Description.ShouldNotBeNull();
        operation.Responses["403"].Description!.ShouldContain("X-Hexalith-Tenant");
        operation.Responses["403"].Description!.ShouldContain("X-Hexalith-Scope");
        operation.Responses["404"].Description.ShouldBe("No command status found for the given message ID in the selected scope.");
    }

    /// <summary>
    /// Verifies that re-running TransformAsync does not duplicate existing scope headers and preserves existing path parameters.
    /// </summary>
    [Fact]
    public async Task TransformAsync_StatusGet_IsIdempotentAndCaseInsensitiveForExistingHeaders() {
        var transformer = new CommandDocumentationTransformer();
        var operation = new OpenApiOperation {
            Parameters =
            [
                new OpenApiParameter {
                    Name = "messageId",
                    In = ParameterLocation.Path,
                    Required = true,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                },
                new OpenApiParameter {
                    Name = "x-hexalith-tenant",
                    In = ParameterLocation.Header,
                    Required = false,
                    Description = "Pre-existing tenant header",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                },
                new OpenApiParameter {
                    Name = "X-Hexalith-Scope",
                    In = ParameterLocation.Query,
                    Required = false,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                },
            ],
        };
        OpenApiOperationTransformerContext context = CreateContext("get", "API/V1/COMMANDS/STATUS/{MESSAGEID}");

        await transformer.TransformAsync(operation, context, CancellationToken.None);
        await transformer.TransformAsync(operation, context, CancellationToken.None);

        operation.Parameters.Count(p => p.In == ParameterLocation.Path && p.Name == "messageId").ShouldBe(1);
        operation.Parameters.Count(p =>
            p.In == ParameterLocation.Header
            && string.Equals(p.Name, "X-Hexalith-Tenant", StringComparison.OrdinalIgnoreCase)).ShouldBe(1);
        operation.Parameters.Count(p =>
            p.In == ParameterLocation.Header
            && string.Equals(p.Name, "X-Hexalith-Scope", StringComparison.OrdinalIgnoreCase)).ShouldBe(1);
        operation.Parameters.Count(p => p.In == ParameterLocation.Query && p.Name == "X-Hexalith-Scope").ShouldBe(1);
    }

    /// <summary>
    /// Verifies that non-status operations do not receive the status scope header parameters.
    /// </summary>
    /// <param name="httpMethod">The HTTP method of the operation.</param>
    /// <param name="relativePath">The relative path of the operation.</param>
    [Theory]
    [InlineData("POST", "api/v1/commands")]
    [InlineData("POST", "api/v1/commands/replay/{correlationId}")]
    [InlineData("GET", "api/v1/commands/status/workload/{tenant}/{messageId}")]
    [InlineData("POST", "api/v1/commands/status/{messageId}")]
    [InlineData("POST", "api/v1/queries")]
    public async Task TransformAsync_OtherOperations_DoNotAddStatusScopeHeaders(string httpMethod, string relativePath) {
        var transformer = new CommandDocumentationTransformer();
        var operation = new OpenApiOperation();
        OpenApiOperationTransformerContext context = CreateContext(httpMethod, relativePath);

        await transformer.TransformAsync(operation, context, CancellationToken.None);

        IEnumerable<IOpenApiParameter> parameters = operation.Parameters ?? [];
        parameters.ShouldNotContain(p =>
            p.In == ParameterLocation.Header
            && (string.Equals(p.Name, "X-Hexalith-Tenant", StringComparison.OrdinalIgnoreCase)
                || string.Equals(p.Name, "X-Hexalith-Scope", StringComparison.OrdinalIgnoreCase)));
    }

    private static OpenApiOperationTransformerContext CreateContext(string httpMethod, string relativePath) =>
        new() {
            DocumentName = "v1",
            Description = new ApiDescription {
                HttpMethod = httpMethod,
                RelativePath = relativePath,
            },
            ApplicationServices = _emptyServices,
        };
}
