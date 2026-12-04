using System.Text.Json;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>Proves source recognition cannot conceal substituted or adjacent credentials.</summary>
public sealed partial class SecretsProtectionTests
{
    /// <summary>Initializer boundaries preserve runtime references without concealing literal or adjacent credentials.</summary>
    [Fact]
    public void SourceContexts_CSharpInitializerBoundariesRetainCredentialChecks()
    {
        const string path = "tests/initializer.cs";
        string field = "Api" + "Token";
        string credential = RandomSecret();
        FindViolations(path, "var settings = new Options { " + field + " = suppliedToken };").ShouldBeEmpty();
        FindViolations(path, "var settings = new Options { " + field + " = values.ApiToken };").ShouldBeEmpty();
        foreach (string expression in new[] { JsonSerializer.Serialize(credential), "suppliedToken + " + JsonSerializer.Serialize(credential) })
        {
            FindViolations(path, "var settings = new Options { " + field + " = " + expression + " };")
                .ShouldBe([path + ":1"]);
        }
        FindViolations(path, "var settings = new Options { " + field + " = suppliedToken };\n"
            + Assignment("pass" + "word", JsonSerializer.Serialize(credential))).ShouldBe([path + ":2"]);
    }

    /// <summary>Only an existing runtime reference may use an empty null-coalescing fallback.</summary>
    [Fact]
    public void SourceContexts_CSharpEmptyFallbackCannotConcealLiteralOperands()
    {
        const string path = "tests/fallback.cs";
        string field = "Api" + "Token";
        foreach (string reference in new[] { "apiToken", "settings.ApiToken", "tokens[0]" })
        {
            FindViolations(path, "[\"" + field + "\"] = " + reference + " ?? \"\",").ShouldBeEmpty();
        }
        string credential = JsonSerializer.Serialize(RandomSecret());
        foreach (string expression in new[] { "apiToken ?? " + credential, credential + " ?? \"\"", "apiToken + " + credential + " ?? \"\"" })
        {
            FindViolations(path, "[\"" + field + "\"] = " + expression + ",").ShouldBe([path + ":1"]);
        }
        FindViolations(path, "[\"" + field + "\"] = apiToken ?? \"\",\n"
            + Assignment("pass" + "word", credential)).ShouldBe([path + ":2"]);
    }

    /// <summary>Decoded JSON keys and content keep JSON credential semantics despite a claimed language.</summary>
    [Fact]
    public void SourceContexts_JsonCredentialMeaningSurvivesEscapedKeysAndClaimedSourceLanguage()
    {
        string credential = RandomSecret();
        string source = "{\n  \"pass\\u0077ord\": " + JsonSerializer.Serialize(credential) + "\n}";
        FindViolations("evidence/capture.json", source).ShouldContain("evidence/capture.json:2");
        FindViolations("Program.cs", source).ShouldContain("Program.cs:2");
        FindViolations("evidence/capture.json", "{\"pass\\u0077ord\":\"\"}").ShouldBeEmpty();
        foreach (string scalar in new[] { JsonSerializer.Serialize(credential), "123456789", "true", "false", "null", "\"\"", "\"${RUNTIME_VALUE}\"" })
        {
            string plain = "{\n  \"password\": " + scalar + "\n}";
            string escaped = plain.Replace("password", "pass\\u0077ord", StringComparison.Ordinal);
            FindViolations("evidence/scalar.json", escaped).ToArray().ShouldBe(FindViolations("evidence/scalar.json", plain).ToArray());
        }
        string dependency = "{\"dependencies\":{\"registry-auth-to\\u006ben\":\"1.2.3\"}}";
        FindViolations("package.json", dependency).ShouldBeEmpty();
        FindViolations("package.json", "{\"registry-auth-to\\u006ben\":\"1.2.3\"}").ShouldNotBeEmpty();
    }

    /// <summary>Decoded names retain the assignment grammar; slash keys do not hide scalar or adjacent credentials.</summary>
    [Fact]
    public void SourceContexts_JsonSlashKeysRetainTheOriginalAssignmentNameGrammar()
    {
        foreach ((string key, string value) in new[]
        {
            ("pkg/runtime/processor/secret", "12345"),
            ("tests/integration/suite/daprd/secret", "98765"),
            ("dapr.io/api-token-secret", JsonSerializer.Serialize("public-reference-name")),
            ("dapr.io/app-token-secret", JsonSerializer.Serialize("another-reference-name")),
        })
        {
            string plain = "{\"" + key + "\":" + value + "}";
            string escaped = plain.Replace("/", "\\u002f", StringComparison.Ordinal);
            FindViolations("evidence/control.json", plain).ShouldBeEmpty();
            FindViolations("evidence/control.json", escaped).ShouldBeEmpty();
            string adjacent = ",\"pass" + "word\":" + JsonSerializer.Serialize(RandomSecret()) + "}";
            FindViolations("evidence/control.json", plain[..^1] + adjacent).ShouldNotBeEmpty();
            FindViolations("evidence/control.json", escaped[..^1] + adjacent).ShouldNotBeEmpty();
        }
        string scalar = Assignment("pass" + "word", RandomSecret());
        FindViolations("evidence/control.json", JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["dapr.io/api-token-secret"] = scalar,
        })).ShouldNotBeEmpty();
    }

    /// <summary>Go runtime fields must occur in code, outside raw strings, quoted strings and comments.</summary>
    [Fact]
    public void SourceContexts_GoRuntimeFieldsCannotHideRawStringCredentials()
    {
        string field = "    Pass" + "word: " + RandomSecret() + ",\n";
        string runtime = "    Pass" + "word: runtimeValue,\n";
        FindViolations("snapshot/runtime.go", "package sample\nvar value = Config{\n" + runtime + "}\n").ShouldBeEmpty();
        foreach (string fragment in new[] { field, runtime })
        {
            FindViolations("snapshot/runtime.go", "package sample\nvar rendered = `\n" + fragment + "`\n").ShouldNotBeEmpty();
            FindViolations("snapshot/runtime.go", "package sample\n/*\n" + fragment + "*/\n").ShouldNotBeEmpty();
        }
        FindViolations("snapshot/runtime.go", "package sample\nvar value = Config{\n" + runtime + "}\n"
            + Assignment("api" + "Key", JsonSerializer.Serialize(RandomSecret()))).ShouldNotBeEmpty();
    }

    /// <summary>Nested JSON is decoded; scalar credentials retain their owning field meaning.</summary>
    [Fact]
    public void SourceContexts_NestedScalarsNeverLoseCredentialMeaning()
    {
        string nested = JsonSerializer.Serialize(new { unrelated = RandomSecret() });
        FindViolations("evidence/tool.json", JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["pass" + "word"] = nested,
        })).ShouldNotBeEmpty();
        string credentials = Assignment("pass" + "word", RandomSecret());
        for (int depth = 0; depth < 4; depth++)
        {
            credentials = JsonSerializer.Serialize(new { text = credentials });
            FindViolations("evidence/tool.json", credentials).ShouldNotBeEmpty();
        }
    }

    /// <summary>Only the complete endpoint grammar proves a runtime credential value.</summary>
    /// <param name="mutation">The alteration to the runtime expression.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("literal")]
    [InlineData("prefix")]
    [InlineData("suffix")]
    [InlineData("adjacent")]
    [InlineData("dictionary")]
    public void SourceContexts_PythonBrokerValuesRejectLiteralOperands(string mutation)
    {
        string password = "{self.password}";
        if (mutation == "literal") password = RandomSecret();
        if (mutation == "prefix") password = string.Concat(RandomSecret(), password);
        if (mutation == "suffix") password += RandomSecret();
        string source = "self.broker_" + "secret = {\"connectionString\": f\"amqps://qualification:" + password
            + "@127.0.0.1:{self.broker_port}/%2F\"}\n";
        if (mutation == "dictionary") source = "self.broker_" + "secret = {\"password\": f\"{runtimeValue}" + RandomSecret() + "\"}\n";
        if (mutation == "adjacent") source += Assignment("pass" + "word", JsonSerializer.Serialize(RandomSecret())) + "\n";
        if (mutation == "none") FindViolations("tools/control.py", source).ShouldBeEmpty();
        else FindViolations("tools/control.py", source).ShouldNotBeEmpty();
        string keyword = "status, body = self.request(url, " + Assignment("token", "token or self.root_token") + ", method=method)\n";
        FindViolations("tools/control.py", keyword).ShouldBeEmpty();
        FindViolations("tools/control.py", keyword.Replace("token or self.root_token", JsonSerializer.Serialize(RandomSecret()), StringComparison.Ordinal))
            .ShouldNotBeEmpty();
    }

    /// <summary>Two Kafka endpoints are recognized only as a complete loopback pair with runtime ports.</summary>
    /// <param name="mutation">The alteration to the endpoint expression.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("first-literal")]
    [InlineData("second-literal")]
    [InlineData("external-host")]
    [InlineData("extra-endpoint")]
    [InlineData("extra-field")]
    [InlineData("adjacent")]
    public void SourceContexts_PythonKafkaEndpointsRequireLoopbackRuntimePorts(string mutation)
    {
        string secondEndpoint = "127.0.0.1:{self.broker2_port}";
        string endpoints = "127.0.0.1:{self.broker_port}," + secondEndpoint;
        if (mutation == "first-literal") endpoints = endpoints.Replace("{self.broker_port}", RandomSecret(), StringComparison.Ordinal);
        if (mutation == "second-literal") endpoints = endpoints.Replace("{self.broker2_port}", RandomSecret(), StringComparison.Ordinal);
        if (mutation == "external-host") endpoints = endpoints.Replace(secondEndpoint, "example.test:{self.broker2_port}", StringComparison.Ordinal);
        if (mutation == "extra-endpoint") endpoints += "," + secondEndpoint;
        string source = "self.broker_" + "secret = {\"brokers\": f\"" + endpoints + "\"";
        if (mutation == "extra-field") source += ", \"pass" + "word\": " + JsonSerializer.Serialize(RandomSecret());
        source += "}\n";
        if (mutation == "adjacent") source += Assignment("pass" + "word", JsonSerializer.Serialize(RandomSecret())) + "\n";

        if (mutation == "none") FindViolations("tools/control.py", source).ShouldBeEmpty();
        else FindViolations("tools/control.py", source).ShouldNotBeEmpty();
    }

    /// <summary>Go runtime field values cannot hide substituted credential bytes.</summary>
    [Fact]
    public void SourceContexts_GoValuesRequireRuntimeSyntax()
    {
        string field = "package control\nfunc read() result { return result{\n" + "    secret: res,\n}}\n";
        FindViolations("source.go", field).ShouldBeEmpty();
        FindViolations("source.go", field.Replace("res,", JsonSerializer.Serialize(RandomSecret()) + ",", StringComparison.Ordinal)).ShouldNotBeEmpty();
    }
}
