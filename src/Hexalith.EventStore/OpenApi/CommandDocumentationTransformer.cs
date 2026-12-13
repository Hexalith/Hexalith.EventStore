using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Hexalith.EventStore.OpenApi;

/// <summary>
/// Restores command endpoint documentation in the runtime OpenAPI document.
/// </summary>
public sealed class CommandDocumentationTransformer : IOpenApiOperationTransformer {
    private const string _tenantScopeHeaderName = "X-Hexalith-Tenant";
    private const string _platformScopeHeaderName = "X-Hexalith-Scope";

    /// <inheritdoc />
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        if (string.Equals(context.Description.RelativePath, "api/v1/commands", StringComparison.OrdinalIgnoreCase)
            && string.Equals(context.Description.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase)) {
            operation.Summary = "Submits a command for asynchronous processing.";
            operation.Description =
                "The command is validated and routed to the appropriate domain aggregate for processing. " +
                "On success, returns 202 Accepted with a Location header pointing to the status polling endpoint. " +
                "The consumer should poll the status endpoint using the returned MessageId until a terminal status is reached.";
            SetResponseDescription(
                operation,
                "202",
                "Command accepted for processing. Check status at the Location header URL.");
        }
        else if (string.Equals(context.Description.RelativePath, "api/v1/commands/status/{messageId}", StringComparison.OrdinalIgnoreCase)
            && string.Equals(context.Description.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase)) {
            operation.Summary = "Gets the current processing status of a command by its exact message ID.";
            operation.Description =
                "Send exactly one authorized scope header: X-Hexalith-Tenant for a tenant, or X-Hexalith-Scope for a platform domain. " +
                "Follow the accepted Location when present, or use the accepted messageId with the original scope. " +
                "A correlation ID is diagnostic only and is not resolved for status lookup.\n\n" +
                "Command Lifecycle States:\n\n" +
                "In-flight states continue polling with the Retry-After interval from the 202 response. " +
                "Terminal states mean the command has reached its final outcome. In-flight states indicate " +
                "the consumer should continue polling with the Retry-After interval.";
            AddStatusScopeHeaderParameters(operation);
            SetResponseDescription(
                operation,
                "403",
                "Forbidden. Send exactly one authorized explicit scope header: X-Hexalith-Tenant or X-Hexalith-Scope.");
            SetResponseDescription(
                operation,
                "404",
                "No command status found for the given message ID in the selected scope.");
        }
        else if (string.Equals(context.Description.RelativePath, "api/v1/commands/replay/{correlationId}", StringComparison.OrdinalIgnoreCase)
            && string.Equals(context.Description.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase)) {
            SetResponseDescription(
                operation,
                "409",
                "The replay identifier is ambiguous or the command is not replayable.");
        }

        return Task.CompletedTask;
    }

    private static void AddStatusScopeHeaderParameters(OpenApiOperation operation) {
        operation.Parameters ??= [];

        AddHeaderParameterIfMissing(
            operation.Parameters,
            _tenantScopeHeaderName,
            "Explicit tenant identifier for tenant-scoped command status lookup. " +
            "Mutually exclusive with X-Hexalith-Scope; send exactly one authorized scope header (sending both or neither returns 403).");

        AddHeaderParameterIfMissing(
            operation.Parameters,
            _platformScopeHeaderName,
            "Explicit platform scope for platform-domain command status lookup (supported values include 'platform:tenants' and 'platform:global-administrators'). " +
            "Mutually exclusive with X-Hexalith-Tenant; send exactly one authorized scope header (sending both or neither returns 403).");
    }

    private static void AddHeaderParameterIfMissing(
        IList<IOpenApiParameter> parameters,
        string name,
        string description) {
        bool alreadyPresent = parameters.Any(parameter =>
            parameter.In == ParameterLocation.Header
            && string.Equals(parameter.Name, name, StringComparison.OrdinalIgnoreCase));
        if (alreadyPresent) {
            return;
        }

        parameters.Add(new OpenApiParameter {
            Name = name,
            In = ParameterLocation.Header,
            Required = false,
            Description = description,
            Schema = new OpenApiSchema {
                Type = JsonSchemaType.String,
            },
        });
    }

    private static void SetResponseDescription(OpenApiOperation operation, string statusCode, string description) {
        if (operation.Responses is not null
            && operation.Responses.TryGetValue(statusCode, out IOpenApiResponse? response)
            && response is OpenApiResponse openApiResponse) {
            openApiResponse.Description = description;
        }
    }
}
