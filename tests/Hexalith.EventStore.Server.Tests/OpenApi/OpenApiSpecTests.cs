extern alias eventstore;

using System.Net;
using System.Text.Json;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.OpenApi;

[Trait("Category", "Integration")]
[Trait("Tier", "2")]
public class OpenApiSpecTests : IClassFixture<OpenApiWebApplicationFactory> {
    private readonly OpenApiWebApplicationFactory _factory;

    public OpenApiSpecTests(OpenApiWebApplicationFactory factory) {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    private async Task<JsonElement> GetOpenApiDocumentAsync() {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/openapi/v1.json").ConfigureAwait(false);
        string content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);

        return JsonSerializer.Deserialize<JsonElement>(content);
    }

    [Fact]
    public async Task OpenApiDocument_ContainsExpectedTopLevelTags() {
        JsonElement doc = await GetOpenApiDocumentAsync();

        doc.TryGetProperty("tags", out JsonElement tags).ShouldBeTrue("OpenAPI document should have tags array");
        string[] tagNames = tags.EnumerateArray()
            .Select(tag => tag.GetProperty("name").GetString())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToArray();

        tagNames.ShouldContain("Commands");
        tagNames.ShouldContain("Queries");
        tagNames.ShouldContain("Validation");
    }

    [Fact]
    public async Task OpenApiDocument_Operations_AreGroupedUnderExpectedTags() {
        JsonElement doc = await GetOpenApiDocumentAsync();

        JsonElement paths = doc.GetProperty("paths");
        OperationHasTag(paths, "/api/v1/commands", "post", "Commands").ShouldBeTrue();
        OperationHasTag(paths, "/api/v1/commands/status/{messageId}", "get", "Commands").ShouldBeTrue();
        OperationHasTag(paths, "/api/v1/queries", "post", "Queries").ShouldBeTrue();
        OperationHasTag(paths, "/api/v1/commands/validate", "post", "Validation").ShouldBeTrue();
        OperationHasTag(paths, "/api/v1/queries/validate", "post", "Validation").ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_ContainsCommandExamplePayload() {
        JsonElement doc = await GetOpenApiDocumentAsync();

        // Navigate to paths -> /api/v1/commands -> post -> requestBody -> content -> application/json -> examples
        doc.TryGetProperty("paths", out JsonElement paths).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/commands", out JsonElement commandsPath).ShouldBeTrue();
        commandsPath.TryGetProperty("post", out JsonElement post).ShouldBeTrue();
        post.TryGetProperty("requestBody", out JsonElement requestBody).ShouldBeTrue();
        requestBody.TryGetProperty("content", out JsonElement contentProp).ShouldBeTrue();
        contentProp.TryGetProperty("application/json", out JsonElement jsonContent).ShouldBeTrue();
        jsonContent.TryGetProperty("examples", out JsonElement examples).ShouldBeTrue("POST /commands should have examples");
        examples.TryGetProperty("IncrementCounter", out JsonElement counterExample).ShouldBeTrue("Should have IncrementCounter named example");

        counterExample.TryGetProperty("value", out JsonElement value).ShouldBeTrue();
        value.TryGetProperty("messageId", out JsonElement messageId).ShouldBeTrue();
        messageId.GetString().ShouldBe("01JAXYZ1234567890ABCDEFGHJ");

        value.TryGetProperty("tenant", out JsonElement tenant).ShouldBeTrue();
        tenant.GetString().ShouldBe("tenant-a");

        value.TryGetProperty("domain", out JsonElement domain).ShouldBeTrue();
        domain.GetString().ShouldBe("counter");

        value.TryGetProperty("aggregateId", out JsonElement aggregateId).ShouldBeTrue();
        aggregateId.GetString().ShouldBe("01JAXYZ1234567890ABCDEFJKM");

        value.TryGetProperty("commandType", out JsonElement commandType).ShouldBeTrue();
        commandType.GetString().ShouldBe("IncrementCounter");

        value.TryGetProperty("payload", out JsonElement payload).ShouldBeTrue();
        payload.ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Fact]
    public async Task OpenApiDocument_AcceptedCommandDescribesOptionalPayloadOmissionReason()
    {
        JsonElement document = await GetOpenApiDocumentAsync();
        JsonElement response = document.GetProperty("paths").GetProperty("/api/v1/commands")
            .GetProperty("post").GetProperty("responses").GetProperty("202").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");
        JsonElement schemas = document.GetProperty("components").GetProperty("schemas");
        JsonElement model = response.TryGetProperty("$ref", out JsonElement modelRef)
            ? schemas.GetProperty(modelRef.GetString()!.Split('/')[^1])
            : response;
        if (model.TryGetProperty("required", out JsonElement required))
        {
            required.EnumerateArray().Select(item => item.GetString()).ShouldNotContain("resultPayloadOmissionReason");
        }

        JsonElement reason = model.GetProperty("properties").GetProperty("resultPayloadOmissionReason");
        if (reason.TryGetProperty("oneOf", out JsonElement alternatives))
        {
            reason = alternatives.EnumerateArray().Single(candidate =>
                !candidate.TryGetProperty("type", out JsonElement type) || type.GetString() != "null");
        }

        JsonElement definition = reason.TryGetProperty("$ref", out JsonElement reasonRef)
            ? schemas.GetProperty(reasonRef.GetString()!.Split('/')[^1])
            : reason;
        definition.TryGetProperty("enum", out JsonElement values).ShouldBeTrue(definition.GetRawText());
        values.EnumerateArray().Select(item => item.GetString()).ShouldBe(["InFlight", "PublishFailed", null]);
    }

    [Fact]
    public async Task OpenApiDocument_CommandEndpoints_ContainXmlDocumentationDescriptions() {
        JsonElement doc = await GetOpenApiDocumentAsync();

        JsonElement paths = doc.GetProperty("paths");
        JsonElement submitOperation = paths.GetProperty("/api/v1/commands").GetProperty("post");
        JsonElement statusOperation = paths.GetProperty("/api/v1/commands/status/{messageId}").GetProperty("get");

        submitOperation.TryGetProperty("description", out JsonElement submitDescriptionElement)
            .ShouldBeTrue(submitOperation.GetRawText());
        statusOperation.TryGetProperty("description", out JsonElement statusDescriptionElement)
            .ShouldBeTrue(statusOperation.GetRawText());
        string? submitDescription = submitDescriptionElement.GetString();
        string? statusDescription = statusDescriptionElement.GetString();

        submitOperation.GetProperty("summary").GetString().ShouldBe("Submits a command for asynchronous processing.");
        _ = submitDescription.ShouldNotBeNull();
        submitDescription.ShouldContain("Location header pointing to the status polling endpoint");
        submitOperation.GetProperty("responses").GetProperty("202").GetProperty("description").GetString().ShouldBe("Command accepted for processing. Check status at the Location header URL.");

        statusOperation.GetProperty("summary").GetString().ShouldBe("Gets the current processing status of a command by its exact message ID.");
        _ = statusDescription.ShouldNotBeNull();
        statusDescription.ShouldContain("exactly one authorized scope header");
        statusDescription.ShouldContain("A correlation ID is diagnostic only and is not resolved for status lookup.");
        statusDescription.ShouldContain("Command Lifecycle States");
        statusDescription.ShouldContain("Terminal states mean the command has reached its final outcome");
        statusOperation.GetProperty("responses").GetProperty("403").GetProperty("description").GetString()
            .ShouldBe("Forbidden. Send exactly one authorized explicit scope header: X-Hexalith-Tenant or X-Hexalith-Scope.");
        statusOperation.GetProperty("responses").GetProperty("404").GetProperty("description").GetString()
            .ShouldBe("No command status found for the given message ID in the selected scope.");
    }

    [Fact]
    public async Task OpenApiDocument_StatusOperation_ModelsMutuallyExclusiveScopeHeaderParameters() {
        JsonElement doc = await GetOpenApiDocumentAsync();

        JsonElement statusOperation = doc.GetProperty("paths")
            .GetProperty("/api/v1/commands/status/{messageId}")
            .GetProperty("get");

        statusOperation.TryGetProperty("parameters", out JsonElement parametersElement)
            .ShouldBeTrue(statusOperation.GetRawText());
        JsonElement[] parameters = [.. parametersElement.EnumerateArray()];

        parameters.ShouldContain(p =>
            p.GetProperty("name").GetString() == "messageId"
            && p.GetProperty("in").GetString() == "path");

        JsonElement tenantHeader = parameters.Single(p =>
            p.GetProperty("in").GetString() == "header"
            && string.Equals(p.GetProperty("name").GetString(), "X-Hexalith-Tenant", StringComparison.OrdinalIgnoreCase));
        tenantHeader.GetProperty("name").GetString().ShouldBe("X-Hexalith-Tenant");
        (!tenantHeader.TryGetProperty("required", out JsonElement tenantRequired) || !tenantRequired.GetBoolean())
            .ShouldBeTrue("X-Hexalith-Tenant must be optional because it is mutually exclusive with X-Hexalith-Scope.");
        tenantHeader.GetProperty("schema").GetProperty("type").GetString().ShouldBe("string");
        string? tenantDescription = tenantHeader.GetProperty("description").GetString();
        _ = tenantDescription.ShouldNotBeNull();
        tenantDescription.ShouldContain("Mutually exclusive with X-Hexalith-Scope");
        tenantDescription.ShouldContain("exactly one");

        JsonElement scopeHeader = parameters.Single(p =>
            p.GetProperty("in").GetString() == "header"
            && string.Equals(p.GetProperty("name").GetString(), "X-Hexalith-Scope", StringComparison.OrdinalIgnoreCase));
        scopeHeader.GetProperty("name").GetString().ShouldBe("X-Hexalith-Scope");
        (!scopeHeader.TryGetProperty("required", out JsonElement scopeRequired) || !scopeRequired.GetBoolean())
            .ShouldBeTrue("X-Hexalith-Scope must be optional because it is mutually exclusive with X-Hexalith-Tenant.");
        scopeHeader.GetProperty("schema").GetProperty("type").GetString().ShouldBe("string");
        string? scopeDescription = scopeHeader.GetProperty("description").GetString();
        _ = scopeDescription.ShouldNotBeNull();
        scopeDescription.ShouldContain("Mutually exclusive with X-Hexalith-Tenant");
        scopeDescription.ShouldContain("exactly one");
        scopeDescription.ShouldContain("platform:tenants");
        scopeDescription.ShouldContain("platform:global-administrators");
    }

    [Fact]
    public async Task OpenApiDocument_NonStatusOperations_DoNotModelStatusScopeHeaderParameters() {
        JsonElement doc = await GetOpenApiDocumentAsync();
        JsonElement paths = doc.GetProperty("paths");

        AssertNoStatusScopeHeaders(paths, "/api/v1/commands", "post");
        AssertNoStatusScopeHeaders(paths, "/api/v1/commands/replay/{correlationId}", "post");
        if (paths.TryGetProperty("/api/v1/commands/status/workload/{tenant}/{messageId}", out _)) {
            AssertNoStatusScopeHeaders(paths, "/api/v1/commands/status/workload/{tenant}/{messageId}", "get");
        }
    }

    [Fact]
    public async Task OpenApiDocument_Declares409ProblemDetailsForReplayButNotStatus()
    {
        JsonElement doc = await GetOpenApiDocumentAsync();

        JsonElement paths = doc.GetProperty("paths");
        paths.GetProperty("/api/v1/commands/status/{messageId}").GetProperty("get")
            .GetProperty("responses").TryGetProperty("409", out _).ShouldBeFalse();
        JsonElement response = paths.GetProperty("/api/v1/commands/replay/{correlationId}").GetProperty("post")
            .GetProperty("responses").GetProperty("409");
        response.GetProperty("description").GetString().ShouldBe("The replay identifier is ambiguous or the command is not replayable.");
        JsonElement schema = response.GetProperty("content")
            .GetProperty("application/problem+json").GetProperty("schema");
        schema.GetProperty("$ref").GetString().ShouldBe("#/components/schemas/ProblemDetails");
    }

    [Fact]
    public async Task SwaggerUi_ReturnsHtml() {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/swagger/index.html");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");

        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("swagger", Case.Insensitive);

        HttpResponseMessage initializerResponse = await client.GetAsync("/swagger/swagger-initializer.js");
        initializerResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        initializerResponse.Content.Headers.ContentType?.MediaType.ShouldBeOneOf("text/javascript", "application/javascript");

        string initializerBody = await initializerResponse.Content.ReadAsStringAsync();
        initializerBody.ShouldContain("SwaggerUIBundle");
        initializerBody.ShouldContain("window.ui");
    }

    private static bool OperationHasTag(JsonElement paths, string path, string method, string expectedTag) {
        if (!paths.TryGetProperty(path, out JsonElement pathElement)
            || !pathElement.TryGetProperty(method, out JsonElement operation)
            || !operation.TryGetProperty("tags", out JsonElement tags)) {
            return false;
        }

        return tags.EnumerateArray()
            .Select(tag => tag.GetString())
            .Any(tag => string.Equals(tag, expectedTag, StringComparison.Ordinal));
    }

    private static void AssertNoStatusScopeHeaders(JsonElement paths, string path, string method) {
        JsonElement operation = paths.GetProperty(path).GetProperty(method);
        if (!operation.TryGetProperty("parameters", out JsonElement parameters)) {
            return;
        }

        foreach (JsonElement parameter in parameters.EnumerateArray()) {
            string? location = parameter.TryGetProperty("in", out JsonElement inElement) ? inElement.GetString() : null;
            string? name = parameter.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : null;
            if (string.Equals(location, "header", StringComparison.OrdinalIgnoreCase)) {
                string.Equals(name, "X-Hexalith-Tenant", StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
                string.Equals(name, "X-Hexalith-Scope", StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
            }
        }
    }
}
