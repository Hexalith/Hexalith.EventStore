extern alias eventstore;

using System.Net;
using System.Reflection;
using System.Text.Json;

using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.OpenApi;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.OpenApi;

[Trait("Category", "Integration")]
[Trait("Tier", "2")]
public class ErrorReferenceEndpointTests : IClassFixture<OpenApiWebApplicationFactory> {
    private readonly OpenApiWebApplicationFactory _factory;

    public ErrorReferenceEndpointTests(OpenApiWebApplicationFactory factory) {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    public static IEnumerable<object[]> ErrorReferenceModels() => ErrorReferenceEndpoints.ErrorModels
        .Select(model => new object[] {
            model.Slug, model.Title, model.StatusCode, new[] { model.ExampleJson }.Concat(model.AdditionalExamples ?? []).ToArray(), model.ResolutionSteps[0],
        });

    [Theory]
    [InlineData("idempotency-conflict", "idempotency_conflict", "The idempotency key cannot be used for this mutation. Use the original intent or submit with a new key.")]
    [InlineData("idempotency-key-expired", "idempotency_key_expired", "Refresh current state, then submit the intended mutation with a new idempotency key.")]
    public async Task ErrorCatalog_ExposesIdempotencyDetailAndReasonCode(string slug, string reasonCode, string detail)
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/problems/catalog.json");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument catalog = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        JsonElement model = catalog.RootElement.EnumerateArray().Single(item => item.GetProperty("slug").GetString() == slug);
        using JsonDocument example = JsonDocument.Parse(model.GetProperty("exampleJson").GetString()!);
        example.RootElement.GetProperty("detail").GetString().ShouldBe(detail);
        example.RootElement.GetProperty("reasonCode").GetString().ShouldBe(reasonCode);
    }

    [Theory]
    [InlineData("idempotency-conflict")]
    [InlineData("idempotency-key-expired")]
    [InlineData("idempotency-admission-failure")]
    public async Task ErrorReference_IdempotencyOutcomesLinkToCanonicalCommandReference(string slug)
    {
        const string commandReference =
            "https://github.com/Hexalith/Hexalith.EventStore/blob/main/docs/reference/command-api.md#stable-idempotency-outcomes";

        using HttpClient client = _factory.CreateClient();
        string html = await client.GetStringAsync($"/problems/{slug}");
        html.ShouldContain($"<a href=\"{commandReference}\">Stable Idempotency Outcomes</a>");

        using JsonDocument catalog = JsonDocument.Parse(await client.GetStringAsync("/problems/catalog.json"));
        JsonElement entry = catalog.RootElement.EnumerateArray().Single(item => item.GetProperty("slug").GetString() == slug);
        entry.GetProperty("documentationUrl").GetString().ShouldBe(commandReference);
    }

    [Fact]
    public async Task ErrorCatalog_ExposesBothRejectionAndUnknownOutcomeAdmissionExamples()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/problems/catalog.json");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument catalog = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        JsonElement admission = catalog.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("slug").GetString() == "idempotency-admission-failure");

        var statuses = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (JsonElement example in admission.GetProperty("additionalExamples").EnumerateArray())
        {
            using JsonDocument document = JsonDocument.Parse(example.GetString()!);
            JsonElement problem = document.RootElement;
            statuses.Add(problem.GetProperty("code").GetString()!, problem.GetProperty("status").GetInt32());
        }

        statuses["idempotency_admission_rejected"].ShouldBe(400);
        statuses["idempotency_outcome_unknown"].ShouldBe(409);
    }

    [Theory]
    [MemberData(nameof(ErrorReferenceModels))]
    public async Task ErrorReferencePage_ReturnsHtmlWithExpectedContent(
        string errorType,
        string title,
        int statusCode,
        string[] examples,
        string firstResolutionStep) {
        ArgumentNullException.ThrowIfNull(examples);
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/problems/{errorType}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"Error type '{errorType}' should return 200");
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");

        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain($"<h1>{WebUtility.HtmlEncode($"{title} ({statusCode})")}</h1>");
        body.ShouldContain("<pre>");
        body.ShouldContain("<h2>Resolution</h2>");
        foreach (string example in examples)
        {
            body.ShouldContain(WebUtility.HtmlEncode(example));
        }
        body.ShouldContain(WebUtility.HtmlEncode(firstResolutionStep));
    }

    [Fact]
    public async Task ErrorReferencePage_CommandAmbiguity_AppliesToReplayOnly()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/problems/command-correlation-ambiguous");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync();

        body.ShouldContain("Replay uses one explicitly authorized scope.");
        body.ShouldContain("It tries an exact message ID first, then the correlation index, then a legacy archive row");
        body.ShouldContain("An ambiguous correlation index in that scope returns this error instead of falling back.");
        body.ShouldContain("Command status GET does not perform correlation lookup.");
        body.ShouldContain("/api/v1/commands/replay/");
        body.ShouldNotContain("/api/v1/commands/status/");
        body.ShouldContain("use it for replay with the original authorized scope");
        body.ShouldNotContain("across authorized tenant scopes");
        body.ShouldContain("Do not infer command success or resubmit the business command");
        body.ShouldContain("response correlationId (the request diagnostic reference)");
    }

    [Fact]
    public async Task ErrorReferencePage_CommandStatusNotFound_RequiresTheExactMessageIdAndOriginalScope()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/problems/command-status-not-found");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync();

        body.ShouldContain("No status record with the exact message ID was found in the selected authorized scope.");
        body.ShouldContain("A correlation ID is not a status lookup key.");
        body.ShouldContain("use the accepted MessageId with the original scope");
        body.ShouldContain("Do not resubmit to recover status.");
    }

    [Fact]
    public async Task ErrorReferencePage_UnknownType_Returns404() {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/problems/does-not-exist");
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ErrorReferencePage_RemainsAvailable_WhenOpenApiIsDisabled() {
        using WebApplicationFactory<eventstore::Program> factory = _factory.WithWebHostBuilder(builder =>
            _ = builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> {
                ["EventStore:OpenApi:Enabled"] = "false",
            })));

        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/problems/validation-error");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");

        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("Validation Error (400)");
    }

    [Fact]
    public void AllProblemTypeUris_HaveCorrespondingErrorModel() {
        // Verify every ProblemTypeUris constant has a matching ErrorReferenceModel
        FieldInfo[] fields = typeof(ProblemTypeUris).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

        var modelSlugs = ErrorReferenceEndpoints.ErrorModels
            .Select(m => m.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (FieldInfo field in fields) {
            if (field.GetValue(null) is string uri) {
                string slug = uri[(uri.LastIndexOf('/') + 1)..];
                modelSlugs.Contains(slug).ShouldBeTrue(
                    $"ProblemTypeUris constant '{field.Name}' (slug: '{slug}') has no matching ErrorReferenceModel");
            }
        }
    }

    [Fact]
    public void AllErrorModels_HaveCorrespondingProblemTypeUri() {
        // Reverse check: every ErrorReferenceModel slug must exist in ProblemTypeUris
        FieldInfo[] fields = typeof(ProblemTypeUris).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

        var uriSlugs = fields
            .Select(f => f.GetValue(null) as string)
            .Where(uri => uri is not null)
            .Select(uri => uri![(uri!.LastIndexOf('/') + 1)..])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (ErrorReferenceEndpoints.ErrorReferenceModel model in ErrorReferenceEndpoints.ErrorModels) {
            uriSlugs.Contains(model.Slug).ShouldBeTrue(
                $"ErrorReferenceModel slug '{model.Slug}' has no corresponding ProblemTypeUris constant");
        }
    }
}
