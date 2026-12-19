
using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Admin.Mcp.Tools;
using Hexalith.EventStore.Testing.Security;

namespace Hexalith.EventStore.Admin.Mcp.Tests;

public class ToolHelperTests {
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized")]
    [InlineData(HttpStatusCode.Forbidden, "unauthorized")]
    [InlineData(HttpStatusCode.BadRequest, "invalid-input")]
    [InlineData(HttpStatusCode.NotFound, "not-found")]
    [InlineData(HttpStatusCode.Conflict, "conflict")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "invalid-operation")]
    [InlineData(HttpStatusCode.InternalServerError, "server-error")]
    [InlineData(HttpStatusCode.BadGateway, "server-error")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "service-unavailable")]
    [InlineData(HttpStatusCode.NotImplemented, "unavailable")]
    public void HandleHttpException_CategorizesStatusCodes(HttpStatusCode statusCode, string expectedStatus) {
        var ex = new HttpRequestException("Test error", null, statusCode);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe(expectedStatus);
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void HandleHttpException_NullStatusCode_ReturnsUnreachable() {
        var ex = new HttpRequestException("Connection refused");

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("unreachable");
    }

    [Fact]
    public void HandleException_TaskCanceledException_ReturnsTimeout() {
        var ex = new TaskCanceledException("The request was canceled");

        string result = ToolHelper.HandleException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("timeout");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("timed out");
    }

    [Fact]
    public void HandleException_HttpRequestException_DelegatesCorrectly() {
        var ex = new HttpRequestException("Unauthorized", null, HttpStatusCode.Unauthorized);

        string result = ToolHelper.HandleException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("unauthorized");
    }

    [Fact]
    public void SerializeResult_ProducesValidCamelCaseJson() {
        var data = new { TestProperty = "value", NestedObject = new { InnerProp = 42 } };

        string result = ToolHelper.SerializeResult(data);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("testProperty").GetString().ShouldBe("value");
        doc.RootElement.GetProperty("nestedObject").GetProperty("innerProp").GetInt32().ShouldBe(42);
    }

    [Fact]
    public void SerializeResult_RawProtectedFields_AreProjectedToSafeDescriptorNames() {
        var data = new {
            TenantId = "acme",
            PayloadJson = ProtectedDataLeakSentinel.ProtectedPayloadPlaintext,
            StateJson = ProtectedDataLeakSentinel.ProtectedSnapshotPlaintext,
            SafeIdentifier = "stream-1",
        };

        string result = ToolHelper.SerializeResult(data);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        result.ShouldNotContain("payloadJson");
        result.ShouldNotContain("stateJson");
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("safeIdentifier").GetString().ShouldBe("stream-1");
        doc.RootElement.GetProperty("payload").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("state").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
    }

    [Fact]
    public void SerializeError_ProducesStandardErrorShape() {
        string result = ToolHelper.SerializeError("not-found", "Entity not found");

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("not-found");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Entity not found");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public void HandleHttpException_5xxStatusCodes_IncludeStatusCodeInMessage(HttpStatusCode statusCode) {
        var ex = new HttpRequestException("Server error", null, statusCode);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        string message = doc.RootElement.GetProperty("message").GetString()!;
        message.ShouldContain(((int)statusCode).ToString());
    }

    [Fact]
    public void HandleException_GenericException_ReturnsServerError() {
        var ex = new InvalidOperationException("Something unexpected happened");

        string result = ToolHelper.HandleException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("server-error");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Unexpected Admin MCP tool error.");
    }

    [Fact]
    public void HandleException_GenericException_DoesNotLeakProtectedSentinel() {
        var ex = new InvalidOperationException(ProtectedDataLeakSentinel.ProtectedProviderExceptionText);

        string result = ToolHelper.HandleException(ex);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("server-error");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Unexpected Admin MCP tool error.");
    }

    [Fact]
    public void HandleException_JsonException_ReturnsServerErrorWithClearMessage() {
        var ex = new JsonException("'<' is an invalid start of a value.");

        string result = ToolHelper.HandleException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("server-error");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Server returned non-JSON response");
    }

    [Fact]
    public void ValidateRequired_ReturnsNull_WhenAllValid() {
        string? result = ToolHelper.ValidateRequired(("value1", "param1"), ("value2", "param2"));

        result.ShouldBeNull();
    }

    [Fact]
    public void ValidateRequired_ReturnsError_WhenEmpty() {
        string? result = ToolHelper.ValidateRequired(("", "tenantId"));

        _ = result.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("tenantId");
    }

    [Fact]
    public void ValidateRequired_ReturnsError_WhenWhitespace() {
        string? result = ToolHelper.ValidateRequired(("valid", "p1"), ("  ", "p2"));

        _ = result.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("p2");
    }

    [Fact]
    public void ValidatePreviewMatchesExecution_ReturnsNull_WhenValuesWouldSurvivePreview() {
        string? result = ToolHelper.ValidatePreviewMatchesExecution(("tenant-1", "tenantId"), (null, "description"));

        result.ShouldBeNull();
    }

    [Fact]
    public void ValidatePreviewMatchesExecution_ReturnsError_WhenValueContainsUnsafeMarker() {
        string? result = ToolHelper.ValidatePreviewMatchesExecution(("Password=[redacted]", "description"));

        _ = result.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("description");
    }

    [Fact]
    public void ValidatePreviewMatchesExecution_ReturnsError_WhenValueExceedsBound() {
        string? result = ToolHelper.ValidatePreviewMatchesExecution((new string('x', 241), "tenantId"));

        _ = result.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("tenantId");
    }

    [Fact]
    public void ValidatePreviewMatchesExecution_RejectsMalformedUtf16AndUnsafeDisplayCharacters() {
        string[] unsafeValues = [
            new string('\uD800', 1),
            new string('\uDC00', 1),
            "projection\u0007hidden",
            "projection\u2028hidden",
            "projection\u2029hidden",
            "projection\u202Ehidden",
            $"projection-{char.ConvertFromUtf32(0xE0001)}hidden",
        ];

        foreach (string value in unsafeValues) {
            string? result = ToolHelper.ValidatePreviewMatchesExecution((value, "projectionName"));

            _ = result.ShouldNotBeNull();
            using var document = JsonDocument.Parse(result);
            document.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        }
    }

    [Theory]
    [InlineData("tenant-1", true)]
    [InlineData("a", true)]
    [InlineData("Tenant-1", false)]
    [InlineData("tenant_1", false)]
    [InlineData("-tenant", false)]
    [InlineData("tenant-", false)]
    public void ValidateTenantId_EnforcesCanonicalGrammar(string tenantId, bool valid) {
        string? result = ToolHelper.ValidateTenantId(tenantId);

        (result is null).ShouldBe(valid);
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void ValidateTenantId_EnforcesLengthBoundary(int length, bool valid) {
        string? result = ToolHelper.ValidateTenantId(new string('a', length));

        (result is null).ShouldBe(valid);
    }

    [Theory]
    [InlineData("projection-1", true)]
    [InlineData(".", false)]
    [InlineData("..", false)]
    [InlineData("../projection", false)]
    [InlineData("projection%2fchild", false)]
    public void ValidatePathSegments_RejectsNormalizingValues(string value, bool valid) {
        string? result = ToolHelper.ValidatePathSegments((value, "value"));

        (result is null).ShouldBe(valid);
    }

    [Fact]
    public void ValidatePathSegments_RejectsMalformedUtf16AndUnsafeDisplayCharacters() {
        string[] unsafeValues = [
            new string('\uD800', 1),
            new string('\uDC00', 1),
            $"projection-{new string('\uD800', 1)}",
            "projection\u0007hidden",
            "projection\u2028hidden",
            "projection\u2029hidden",
            "projection\u202Ehidden",
            $"projection-{char.ConvertFromUtf32(0xE0001)}hidden",
        ];

        foreach (string value in unsafeValues) {
            string? result = ToolHelper.ValidatePathSegments((value, "value"));

            _ = result.ShouldNotBeNull();
            using var document = JsonDocument.Parse(result);
            document.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        }
    }

    [Fact]
    public void ValidatePathSegments_AllowsValidNonFormatSurrogatePairs() {
        string validSurrogatePair = $"projection-{char.ConvertFromUtf32(0x1F680)}";

        ToolHelper.ValidatePathSegments((validSurrogatePair, "value")).ShouldBeNull();
    }

    [Fact]
    public void SerializeResult_EmptyMessageStaysEmpty()
    {
        string result = ToolHelper.SerializeResult(new { Message = string.Empty });

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("message").GetString().ShouldBe(string.Empty);
    }

    [Fact]
    public void SerializeResult_EmptyNonMessageStringsStayEmpty()
    {
        string result = ToolHelper.SerializeResult(new {
            Empty = string.Empty,
            Nested = new { Empty = string.Empty },
            Values = new[] { string.Empty, "present" },
        });

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("empty").GetString().ShouldBe(string.Empty);
        document.RootElement.GetProperty("nested").GetProperty("empty").GetString().ShouldBe(string.Empty);
        document.RootElement.GetProperty("values")[0].GetString().ShouldBe(string.Empty);
        document.RootElement.GetProperty("values")[1].GetString().ShouldBe("present");
    }

    [Fact]
    public void SerializePreview_EmptyOptionalParameterStaysEmpty()
    {
        string result = ToolHelper.SerializePreview(
            "backup-trigger",
            "Start a deferred backup request",
            "POST /api/v1/admin/backups/acme",
            new { description = string.Empty },
            "The request is deferred.",
            "Admin");

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("parameters").GetProperty("description").GetString().ShouldBe(string.Empty);
    }

    [Fact]
    public void SerializeResult_MessageIsBoundedAndRedactsUnsafeMarkers() {
        var data = new {
            Success = true,
            Message = ProtectedDataLeakSentinel.ProtectedProviderExceptionText + new string('x', 300),
        };

        string result = ToolHelper.SerializeResult(data);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        string message = doc.RootElement.GetProperty("message").GetString()!;
        message.ShouldBe("Protected diagnostic text redacted.");
        message.Length.ShouldBeLessThanOrEqualTo(240);
    }

    [Fact]
    public void SerializeResult_OrdinaryNonMessageStringsAreLengthBounded() {
        var data = new { SafeIdentifier = new string('a', 500) };

        string result = ToolHelper.SerializeResult(data);

        using var doc = JsonDocument.Parse(result);
        string value = doc.RootElement.GetProperty("safeIdentifier").GetString()!;
        value.Length.ShouldBe(240);
        value.ShouldEndWith("...");
    }

    [Fact]
    public void SerializePreview_ProducesCorrectShape() {
        string result = ToolHelper.SerializePreview(
            "projection-pause",
            "Pause projection 'OrderSummary' for tenant 'acme'",
            "POST /api/v1/admin/projections/acme/OrderSummary/pause",
            new { tenantId = "acme", projectionName = "OrderSummary" },
            "This will stop the projection.",
            "Operator");

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("preview").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("action").GetString().ShouldBe("projection-pause");
        doc.RootElement.GetProperty("description").GetString()!.ShouldContain("OrderSummary");
        doc.RootElement.GetProperty("endpoint").GetString()!.ShouldContain("POST");
        doc.RootElement.GetProperty("parameters").GetProperty("tenantId").GetString().ShouldBe("acme");
        doc.RootElement.GetProperty("warning").GetString()!.ShouldNotBeNullOrWhiteSpace();
        doc.RootElement.GetProperty("target").GetString()!.ShouldContain("OrderSummary");
        doc.RootElement.GetProperty("impact").GetString().ShouldBe("This will stop the projection.");
        doc.RootElement.GetProperty("requiredPermission").GetString().ShouldBe("Operator");
    }

    [Fact]
    public void SerializePreview_DoesNotLeakProtectedSentinelFromTextOrParameters() {
        string result = ToolHelper.SerializePreview(
            "backup-restore",
            $"Restore backup containing {ProtectedDataLeakSentinel.ProtectedPayloadPlaintext}",
            $"POST /api/v1/admin/backups/{ProtectedDataLeakSentinel.ProtectedConnectionString}/restore",
            new {
                payloadJson = ProtectedDataLeakSentinel.ProtectedPayloadPlaintext,
                safeIdentifier = "backup-1",
                nested = new {
                    ordinaryText = ProtectedDataLeakSentinel.ProtectedProviderExceptionText,
                },
            },
            ProtectedDataLeakSentinel.ProtectedProviderExceptionText,
            "Admin");

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("preview").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("parameters").GetProperty("safeIdentifier").GetString().ShouldBe("backup-1");
        doc.RootElement.GetProperty("parameters").GetProperty("nested").GetProperty("ordinaryText").GetString().ShouldBe("Preview parameter redacted.");
        // P15 — assert each unsafe-text field collapsed to its fallback replacement, not just sentinel-free.
        doc.RootElement.GetProperty("description").GetString().ShouldBe("Preview description redacted.");
        doc.RootElement.GetProperty("endpoint").GetString().ShouldBe("Preview endpoint redacted.");
        doc.RootElement.GetProperty("warning").GetString().ShouldBe("Preview warning redacted.");
        // P15 — assert the raw-capable key was projected to the descriptor name (not just absent).
        doc.RootElement.GetProperty("parameters").GetProperty("payload").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
    }

    [Fact]
    public void SerializePreview_AndSerializeError_BoundEveryTextValue()
    {
        string longText = new('x', 500);

        string preview = ToolHelper.SerializePreview(
            longText,
            longText,
            longText,
            new { ordinaryText = longText, nested = new[] { longText } },
            longText,
            longText);
        string error = ToolHelper.SerializeError(longText, longText);

        using JsonDocument previewDocument = JsonDocument.Parse(preview);
        AssertAllStringsBounded(previewDocument.RootElement, 240);
        using JsonDocument errorDocument = JsonDocument.Parse(error);
        AssertAllStringsBounded(errorDocument.RootElement, 240);
    }

    [Fact]
    public void SerializeResult_RestrictsMarkerRedactionToRawCapableKeys_PerD2() {
        // D2 — benign free-text values mentioning marker substrings under safe keys must NOT be replaced.
        var data = new {
            safeGuidance = "Inspect connectionString status via /api/v1/admin/diagnostics.",
            payloadJson = ProtectedDataLeakSentinel.ProtectedPayloadPlaintext,
        };

        string result = ToolHelper.SerializeResult(data);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        // Safe text under a non-raw-capable key survives untouched.
        doc.RootElement.GetProperty("safeGuidance").GetString().ShouldBe("Inspect connectionString status via /api/v1/admin/diagnostics.");
        // Raw-capable key is projected to a descriptor.
        doc.RootElement.GetProperty("payload").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
    }

    [Fact]
    public void SerializeResult_NestedAndStringifiedJson_AreSentinelFree_PerP22() {
        // P22 — nested objects under safe keys are recursively sanitized; stringified JSON in non-raw-capable
        // keys remains unsanitized (it's just a string), but its raw-capable key counterparts get descriptorised.
        var data = new {
            outer = new {
                inner = new {
                    payloadJson = ProtectedDataLeakSentinel.ProtectedPayloadPlaintext,
                    stateJson = ProtectedDataLeakSentinel.ProtectedSnapshotPlaintext,
                },
            },
        };

        string result = ToolHelper.SerializeResult(data);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("outer").GetProperty("inner").GetProperty("payload").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("outer").GetProperty("inner").GetProperty("state").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
    }

    [Fact]
    public void SerializeResult_AllRawCapableFieldKinds_AreProjectedToDescriptors_PerP21() {
        // P21 — every key listed in IsRawCapableProperty gets descriptorised, regardless of category.
        var data = new {
            commandPayload = ProtectedDataLeakSentinel.ProtectedPayloadPlaintext,
            providerMetadata = ProtectedDataLeakSentinel.ProtectedProviderPrivateBlob,
            providerPrivateMetadata = ProtectedDataLeakSentinel.ProtectedProviderPrivateBlob,
            stateStoreKey = ProtectedDataLeakSentinel.ProtectedStateStoreKey,
            connectionString = ProtectedDataLeakSentinel.ProtectedConnectionString,
            keyAlias = ProtectedDataLeakSentinel.ProtectedKeyAlias,
            rawResponseBody = "raw body containing PROTECTED_marker",
            stackTrace = "at Provider.Throws() — PROTECTED_marker",
            exceptionText = ProtectedDataLeakSentinel.ProtectedProviderExceptionText,
            continuationToken = "opaque-cursor-value",
            cursor = "opaque-cursor-value",
            configuration = "{\"secret\":\"opaque\"}",
            rawYamlContent = "secret: opaque",
            details = "raw consistency details",
            errorMessage = "raw consistency failure detail",
        };

        string result = ToolHelper.SerializeResult(data);

        ProtectedDataLeakSentinel.AssertNoLeak([result]);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("payload").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("metadata").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("stateStoreKeyStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("connectionStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("keyStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("responseStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("diagnostic").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("continuationStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("cursorStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("configurationStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("rawConfigurationStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("detailsStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
        doc.RootElement.GetProperty("errorStatus").GetProperty("placeholder").GetString().ShouldBe("Protected content redacted.");
    }

    [Theory]
    [InlineData("Bearer " + "eyJhbGciOiJIUzI1NiJ9.payload.signature")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJhZG1pbiJ9.abcdefgh12345678")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.IHsic3ViIjoiYWRtaW4ifQ.abcdefgh12345678")]
    [InlineData("IHsiYWxnIjoiSFMyNTYifQ.eyJzdWIiOiJhZG1pbiJ9.abcdefgh12345678")]
    [InlineData("{\"client_secret\":\"secret-value\"}")]
    [InlineData("{\"accessToken\":\"secret-value\"}")]
    [InlineData("{\"refreshToken\":\"secret-value\"}")]
    [InlineData("{\"idToken\":\"secret-value\"}")]
    [InlineData("{\"clientSecret\":\"secret-value\"}")]
    [InlineData("{\"apiKey\":\"secret-value\"}")]
    [InlineData("client_secret" + "=secret-value")]
    [InlineData("https://example.test/callback#access_token" + "=secret-value")]
    [InlineData("https://example.test/callback?access%5Ftoken=secret-value")]
    [InlineData("https://example.test/callback?%61ccess_token=secret-value")]
    [InlineData("https://example.test/download?sig=secret-value")]
    [InlineData("(Bearer " + "secret-token)")]
    [InlineData("eyJhbGciOiJub25lIn0.cGF5bG9hZA.")]
    [InlineData("https://operator:" + "password@example.test/path")]
    [InlineData("https://operator%3A" + "password@example.test/path")]
    [InlineData("https://" + "secret-token@example.test/path")]
    [InlineData("https://secret-token%40example.test/path")]
    public void SerializeResult_RedactsCredentialShapesUnderOrdinaryKeys(string credential) {
        string result = ToolHelper.SerializeResult(new { ordinaryText = credential });

        result.ShouldNotContain(credential);
        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("ordinaryText").GetString().ShouldBe("Protected output text redacted.");
    }

    [Fact]
    public void SerializeResult_OversizedJwtHeaderIsRedactedWithoutDecodingIt()
    {
        string sample = $"{new string('a', 4096)}.payload.signature1234";

        string result = ToolHelper.SerializeResult(new { ordinaryText = sample });

        result.ShouldNotContain(sample);
        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("ordinaryText").GetString().ShouldBe("Protected output text redacted.");
    }

    [Theory]
    [InlineData("access_token")]
    [InlineData("accessToken")]
    [InlineData("refresh_token")]
    [InlineData("refreshToken")]
    [InlineData("id_token")]
    [InlineData("idToken")]
    [InlineData("token")]
    [InlineData("password")]
    [InlineData("secret")]
    [InlineData("client_secret")]
    [InlineData("clientSecret")]
    [InlineData("api_key")]
    [InlineData("apiKey")]
    [InlineData("authorization")]
    [InlineData("sig")]
    public void SerializeResult_RedactsEverySupportedQuerySecretAlias(string alias) {
        string result = ToolHelper.SerializeResult(new {
            healthLink = $"https://example.test/health?{alias}=secret-value",
        });

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("healthLink").GetString().ShouldBe("Protected output text redacted.");
    }

    [Fact]
    public void SerializeResult_RedactsPercentEncodedQuerySecretsAndKeepsValuelessKeys()
    {
        string result = ToolHelper.SerializeResult(new {
            encoded = "https://example.test/health%3Faccess_token%3Dsecret-value",
            doubleEncoded = "https://example.test/health?%2561ccess_token=secret-value",
            empty = "https://example.test/health?sig=",
        });

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("encoded").GetString().ShouldBe("Protected output text redacted.");
        document.RootElement.GetProperty("doubleEncoded").GetString().ShouldBe("Protected output text redacted.");
        document.RootElement.GetProperty("empty").GetString().ShouldBe("https://example.test/health?sig=");
    }

    [Fact]
    public void DottedTypeNamesRemainSupportSafeInPreviewAndResults() {
        const string dottedTypeName = "Hexalith.EventStore.Administration";

        ToolHelper.ValidatePreviewMatchesExecution((dottedTypeName, "projectionName")).ShouldBeNull();
        string result = ToolHelper.SerializeResult(new { projectionName = dottedTypeName });

        using var document = JsonDocument.Parse(result);
        document.RootElement.GetProperty("projectionName").GetString().ShouldBe(dottedTypeName);
    }

    // P13 — Defense-in-depth recursion bound (MaxSanitizeDepth = 64) is coded inside both
    // ToolHelper.SanitizeNode and JsonOutputFormatter.SanitizeNode. End-to-end verification through
    // SerializeResult is not feasible because System.Text.Json's own SerializeToNode/MaxDepth (64)
    // throws on deeper input before our sanitizer is reached. The bound is therefore covered by
    // code review and remains as belt-and-braces protection if upstream limits are raised.

    [Fact]
    public void HandleHttpException_409_ReturnsConflict() {
        var ex = new HttpRequestException("Projection already paused", null, HttpStatusCode.Conflict);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("conflict");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("Operation conflict");
    }

    [Fact]
    public void HandleHttpException_422_ReturnsInvalidOperation() {
        var ex = new HttpRequestException("Cannot pause already-paused projection", null, HttpStatusCode.UnprocessableEntity);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-operation");
        doc.RootElement.GetProperty("message").GetString()!.ShouldContain("Operation rejected");
    }

    [Fact]
    public void HandleHttpException_503_ReturnsTenantServiceUnavailableMessage() {
        var ex = new HttpRequestException("Service unavailable", null, HttpStatusCode.ServiceUnavailable);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("service-unavailable");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Tenant service temporarily unavailable. Retry shortly.");
    }

    [Fact]
    public void HandleHttpException_501_ReturnsCanonicalUnavailableMessage() {
        var ex = new HttpRequestException("Not Implemented", null, HttpStatusCode.NotImplemented);

        string result = ToolHelper.HandleHttpException(ex);

        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("unavailable");
        doc.RootElement.GetProperty("message").GetString().ShouldBe("Unavailable in this release.");
    }

    private static void AssertAllStringsBounded(JsonElement element, int maxLength)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            element.GetString()!.Length.ShouldBeLessThanOrEqualTo(maxLength);
            return;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                AssertAllStringsBounded(property.Value, maxLength);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                AssertAllStringsBounded(item, maxLength);
            }
        }
    }
}
