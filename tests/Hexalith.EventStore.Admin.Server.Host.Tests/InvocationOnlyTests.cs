using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Host.Tests;

/// <summary>Exercises the minimal host and its dedicated local-sidecar transport.</summary>
public sealed class InvocationOnlyTests
{
    private const string Path = "/api/v1/admin/streams/GetRecentlyActiveStreams";
    private const string Assertion = EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName;

    [Theory]
    [InlineData("StateStoreName", "")]
    [InlineData("EventStoreDaprHttpEndpoint", "")]
    [InlineData("StateStoreName", "statestore")]
    [InlineData("EventStoreDaprHttpEndpoint", "http://localhost")]
    public void RefusesLegacyBindings(string name, string value)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["AdminServer:" + name] = value })));
        Should.Throw<InvalidOperationException>(() => factory.CreateClient()).Message.ShouldContain("InvocationOnly");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RebuildsOneInvocationWithoutClientRoutingOrControlHeaders(bool explicitProfile)
    {
        int calls = 0;
        string token = CreateHumanToken();
        using var factory = Host((call, _) =>
        {
            calls++;
            call.Method.ShouldBe(HttpMethod.Get);
            call.RequestUri!.PathAndQuery.ShouldBe("/v1.0/invoke/eventstore/method/internal/admin/v1/streams/activity?tenantId=all&domain=orders&count=50");
            call.Headers.Authorization!.Parameter.ShouldBe(token);
            call.Headers.Contains("dapr-app-id").ShouldBeFalse();
            call.RequestUri.Host.ShouldBe("127.0.0.1");
            call.RequestUri.Port.ShouldBe(3551);
            call.Headers.GetValues("dapr-api-token").Single().ShouldBe("__HEXALITH_DAPR_API_TOKEN__");
            call.Headers.Contains("dapr-caller-app-id").ShouldBeFalse();
            call.Headers.Contains("X-Forwarded-Host").ShouldBeFalse();
            call.Headers.Contains(Assertion).ShouldBeFalse();
            var content = JsonContent.Create(Page(), new MediaTypeHeaderValue("Application/Json"));
            return Task.FromResult(new HttpResponseMessage { Content = content });
        }, explicitProfile: explicitProfile);
        using HttpClient client = factory.CreateClient();
        factory.Services.GetRequiredService<IConfiguration>()["AdminServer:Profile"]
            .ShouldBe(explicitProfile ? "InvocationOnly" : null);
        factory.Services.GetService<DaprClient>().ShouldBeNull();
        factory.Services.GetService<IStreamQueryService>().ShouldBeNull();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        foreach (string header in new[] { "dapr-app-id", "dapr-api-token", "dapr-caller-app-id", "X-Forwarded-Host" })
        {
            client.DefaultRequestHeaders.Add(header, "forged");
        }

        var ct = TestContext.Current.CancellationToken;
        (await client.GetAsync("/api/v1/admin/health", ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var response = await client.GetAsync(Path + "?tenantId=ALL&domain=Orders", ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        calls.ShouldBe(1);
    }

    [Theory]
    [InlineData("", null, 400)]
    [InlineData("?tenantId=system", null, 400)]
    [InlineData("?tenantId=-all", null, 400)]
    [InlineData("?tenantId=all&tenantId=all", null, 400)]
    [InlineData("?tenantId=all&tenant=other", null, 400)]
    [InlineData("?tenantId=all", "X-Hexalith-Scope", 400)]
    [InlineData("?tenantId=all", "X-Hexalith-Tenant", 400)]
    [InlineData("?tenantId=all&count=101", null, 400)]
    [InlineData("?tenantId=all&count=0", null, 400)]
    [InlineData("?tenantId=all&count=1%00", null, 400)]
    [InlineData("?tenantId=all&continuationToken=a", null, 400)]
    [InlineData("?tenantId=other", null, 403)]
    [InlineData("?tenantId=all", Assertion, 403)]
    [InlineData("?tenantId=all", "no-role", 403)]
    [InlineData("?tenantId=all", "no-grant", 403)]
    [InlineData("?tenantId=all", "invalid", 401)]
    [InlineData("?tenantId=all", "wrong-audience", 401)]
    public async Task DeniedBeforeInvocation(string query, string? scenario, int status)
    {
        int calls = 0;
        using var factory = Host((_, _) => { calls++; throw new InvalidOperationException(); });
        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", scenario switch
        {
            "invalid" => "invalid",
            "wrong-audience" => CreateHumanToken(audience: "unrelated"),
            "no-role" => CreateHumanToken(role: false),
            "no-grant" => CreateHumanToken(permission: false),
            _ => CreateHumanToken(),
        });
        if (scenario?.StartsWith("X-", StringComparison.Ordinal) == true)
        {
            client.DefaultRequestHeaders.Add(scenario, "forged");
        }

        using var response = await client.GetAsync(Path + query, TestContext.Current.CancellationToken);
        ((int)response.StatusCode).ShouldBe(status);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        calls.ShouldBe(0);
    }

    [Theory]
    [InlineData("HTTP/1.1", "length")]
    [InlineData("HTTP/1.1", "chunked")]
    [InlineData("HTTP/2", "stream")]
    [InlineData("HTTP/3", "stream")]
    public async Task RefusesGetBodiesBeforeInvocation(string protocol, string framing)
    {
        int calls = 0;
        using var factory = Host((_, _) => { calls++; throw new InvalidOperationException(); });
        var result = await factory.Server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Get;
            context.Request.Protocol = protocol;
            context.Request.Path = Path;
            context.Request.QueryString = new QueryString("?tenantId=all");
            context.Request.Headers.Authorization = "Bearer " + CreateHumanToken();
            if (framing == "length") context.Request.ContentLength = 1;
            else if (framing == "chunked") context.Request.Headers.TransferEncoding = "chunked";
            else
            {
                var feature = Substitute.For<IHttpRequestBodyDetectionFeature>();
                feature.CanHaveBody.Returns(true);
                context.Features.Set(feature);
            }
        }, TestContext.Current.CancellationToken);
        result.Response.StatusCode.ShouldBe(400);
        calls.ShouldBe(0);
    }

    [Theory]
    [InlineData(400, "60", null)]
    [InlineData(401, null, null)]
    [InlineData(403, null, null)]
    [InlineData(429, "60", "60")]
    [InlineData(429, "86400", "86400")]
    [InlineData(429, "86401", null)]
    [InlineData(429, "private", null)]
    [InlineData(429, "1, 2", null)]
    [InlineData(429, null, null)]
    public async Task SanitizesOwnerRefusals(int status, string? retry, string? expected)
    {
        int calls = 0;
        using var factory = Host((_, _) =>
        {
            calls++;
            var result = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("private") };
            if (retry is not null) result.Headers.TryAddWithoutValidation("Retry-After", retry);
            return Task.FromResult(result);
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        var ct = TestContext.Current.CancellationToken;
        using var response = await client.GetAsync(Path + "?tenantId=all", ct);
        calls.ShouldBe(1);
        ((int)response.StatusCode).ShouldBe(status);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Headers.Contains("Retry-After").ShouldBe(expected is not null);
        response.Headers.RetryAfter?.ToString().ShouldBe(expected);
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldNotContain("private");
        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("correlationId").GetString().ShouldBe(response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task ConvertsOwnerRetryDateToBoundedSeconds()
    {
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(DateTimeOffset.UnixEpoch);
        using var factory = Host((_, _) =>
        {
            var result = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            result.Headers.RetryAfter = new RetryConditionHeaderValue(DateTimeOffset.UnixEpoch.AddMinutes(2));
            return Task.FromResult(result);
        }).WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton(clock)));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        using var response = await client.GetAsync(Path + "?tenantId=all", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter?.Delta.ShouldBe(TimeSpan.FromMinutes(2));
    }

    [Theory]
    [InlineData("tenant", 502)]
    [InlineData("domain", 502)]
    [InlineData("lifecycle", 502)]
    [InlineData("future", 502)]
    [InlineData("bad-cursor", 502)]
    [InlineData("exact-age", 502)]
    [InlineData("malformed", 502)]
    [InlineData("redirect", 502)]
    [InlineData("timeout", 503)]
    [InlineData("upstream-timeout", 503)]
    [InlineData("outage", 503)]
    public async Task SanitizesFailures(string scenario, int status)
    {
        int calls = 0;
        using var factory = Host(async (_, ct) =>
        {
            calls++;
            if (scenario == "timeout") await Task.Delay(Timeout.Infinite, ct);
            StreamActivityPage page = Page();
            StreamActivity row = page.Items[0];
            return scenario switch
            {
                "upstream-timeout" => new(HttpStatusCode.RequestTimeout),
                "redirect" => new(HttpStatusCode.Redirect),
                "outage" => new(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("private") },
                "malformed" => new() { Content = new StringContent("{private", Encoding.UTF8, "application/json") },
                "bad-cursor" => new() { Content = JsonContent.Create(page with { TotalCount = 2, ContinuationToken = "a" }) },
                "exact-age" => new() { Content = JsonContent.Create(page with { SourceAgeUpperBound = TimeSpan.FromSeconds(31) }) },
                _ => new() { Content = JsonContent.Create(page with { Items = [scenario switch
                {
                    "tenant" => row with { TenantId = "private" },
                    "domain" => row with { Domain = "private" },
                    "lifecycle" => row with { LifecycleStatus = "private" },
                    _ => row with { LastActivityUtc = DateTimeOffset.UtcNow.AddDays(1) },
                }] }) },
            };
        });
        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        var ct = TestContext.Current.CancellationToken;
        using var response = await client.GetAsync(Path + "?tenantId=all&domain=orders&count=1", ct);
        ((int)response.StatusCode).ShouldBe(status);
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldNotContain("private");
        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("correlationId").GetString().ShouldBe(response.Headers.GetValues("X-Correlation-ID").Single());
        calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 502)]
    public async Task OnlyForwardsStalePagesWithAnAgeBound(bool rounded, int status)
    {
        using var factory = Host((_, _) =>
        {
            StreamActivityPage page = Page();
            DateTimeOffset now = page.ObservedAtUtc;
            var hour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddHours(-2);
            var latest = hour.AddMinutes(17);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = JsonContent.Create(page with
                {
                    Items = [page.Items[0] with { LastActivityUtc = latest }],
                    SourceStatus = "Stale",
                    SourceAgeUpperBound = now - (rounded ? hour : latest),
                }),
            });
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        using var response = await client.GetAsync(Path + "?tenantId=all", TestContext.Current.CancellationToken);
        ((int)response.StatusCode).ShouldBe(status);
    }

    [Theory]
    [InlineData(131072, 200)]
    [InlineData(131073, 502)]
    public async Task CapsValidJsonBeforeReserialization(int size, int status)
    {
        using var factory = Host((_, _) =>
        {
            string json = JsonSerializer.Serialize(Page(), JsonSerializerOptions.Web);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent(json.PadRight(size), Encoding.UTF8, "application/json"),
            });
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        using var response = await client.GetAsync(Path + "?tenantId=all", TestContext.Current.CancellationToken);
        ((int)response.StatusCode).ShouldBe(status);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Theory]
    [InlineData("HTTP/1.1 302 Found\r\nLocation: /unexpected\r\nContent-Length: 0\r\n\r\n")]
    [InlineData("invalid status line\r\n\r\n")]
    [InlineData("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{")]
    public async Task RealTransportRejectsRedirectsAndInvalidResponsesWithoutAnotherSend(string reply)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string port = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
        using var factory = Host(null, port);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = deadline.Token;
        Task<HttpResponseMessage> pending = client.GetAsync(Path + "?tenantId=all", ct);
        using (var socket = await listener.AcceptTcpClientAsync(ct))
        {
            using var stream = socket.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            (await reader.ReadLineAsync(ct)).ShouldStartWith("GET /v1.0/invoke/eventstore/method/internal/admin/v1/streams/activity?");
            while (await reader.ReadLineAsync(ct) is { Length: > 0 }) { }
            await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), ct);
        }

        using var response = await pending;
        listener.Pending().ShouldBeFalse();
        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        document.RootElement.GetProperty("correlationId").GetString().ShouldBe(response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Theory]
    [InlineData(200)]
    [InlineData(401)]
    [InlineData(503)]
    [InlineData(408)]
    public async Task LivenessStaysLocalAndReadinessUsesOnlyAnAssertion(int status)
    {
        List<HttpRequestMessage> calls = [];
        int cancellations = 0;
        using var factory = Host(async (call, ct) =>
        {
            calls.Add(call);
            if (status == 408)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    cancellations++;
                    throw;
                }
            }
            return new((HttpStatusCode)status);
        });
        using HttpClient client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        (await client.GetAsync("/alive", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        calls.ShouldBeEmpty();
        foreach (string path in new[] { "/ready", "/health" })
        {
            (await client.GetAsync(path, ct)).StatusCode.ShouldBe(status == 200 ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable);
        }
        cancellations.ShouldBe(status == 408 ? 2 : 0);
        calls.Count.ShouldBe(2);
        foreach (var call in calls)
        {
            call.Headers.Authorization.ShouldBeNull();
            call.RequestUri!.AbsolutePath.ShouldEndWith("/internal/admin/v1/ready");
            var token = new JwtSecurityTokenHandler().ReadJwtToken(call.Headers.GetValues(Assertion).Single());
            token.Audiences.Single().ShouldBe("eventstore");
            token.Payload["azp"].ShouldBe("eventstore-admin");
            token.Payload["eventstore:operation"].ShouldBe("admin:ready");
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "local")]
    [InlineData("0", "local")]
    [InlineData("65536", "local")]
    [InlineData("invalid", "local")]
    [InlineData("3500\0", "local")]
    [InlineData("3500", null)]
    [InlineData("3500", " ")]
    [InlineData("3500", "first,second")]
    public async Task MissingOrInvalidSidecarSettingsRefuseEverySend(string? port, string? token)
    {
        int calls = 0;
        using var factory = Host((_, _) => { calls++; throw new InvalidOperationException(); }, port, token);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        var ct = TestContext.Current.CancellationToken;
        (await client.GetAsync("/alive", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync(Path + "?tenantId=all", ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        calls.ShouldBe(0);
    }

    [Fact]
    public async Task PlatformHandlerReplacesExistingCredentialsAndRefusesRetargeting()
    {
        int calls = 0;
        using var factory = Host((call, _) =>
        {
            calls++;
            call.Headers.GetValues("dapr-api-token").Single().ShouldBe("__HEXALITH_DAPR_API_TOKEN__");
            call.Headers.Contains("dapr-app-id").ShouldBeFalse();
            if (call.RequestUri!.AbsolutePath.EndsWith("/ready", StringComparison.Ordinal))
            {
                call.Headers.Authorization.ShouldBeNull();
                call.Headers.GetValues(Assertion).Single().ShouldNotBe("forged");
            }
            else
            {
                call.Headers.Contains(Assertion).ShouldBeFalse();
                call.Headers.Authorization!.Scheme.ShouldBe("Bearer");
            }

            return Task.FromResult(new HttpResponseMessage());
        });
        var client = factory.Services.GetRequiredKeyedService<HttpClient>("eventstore-admin-local-sidecar");
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateHumanToken());
        foreach (string header in new[] { "dapr-api-token", "dapr-app-id", Assertion })
        {
            client.DefaultRequestHeaders.Add(header, "forged");
        }
        var ct = TestContext.Current.CancellationToken;
        using var activity = await client.GetAsync("streams/activity?tenantId=all", ct);
        using var ready = await client.GetAsync("ready", ct);
        await Should.ThrowAsync<InvalidOperationException>(() => client.GetAsync("http://untrusted.invalid/ready", ct));
        await Should.ThrowAsync<InvalidOperationException>(() => client.GetAsync("other", ct));
        calls.ShouldBe(2);
    }

    private static WebApplicationFactory<Program> Host(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? handler,
        string? port = "3551", string? token = "__HEXALITH_DAPR_API_TOKEN__", bool explicitProfile = false)
        => new InvocationHostFactory(explicitProfile).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DAPR_HTTP_PORT"] = port,
                ["DAPR_API_TOKEN"] = token,
                ["DAPR_HTTP_ENDPOINT"] = "http://untrusted.invalid",
            }));
            if (handler is not null)
            {
                builder.ConfigureServices(services => services.AddKeyedSingleton<HttpMessageHandler>(
                    "eventstore-admin-local-sidecar", (_, _) => new ActivityHandler(handler)));
            }
        });

    private static StreamActivityPage Page()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new([new("all", "orders", "Case", 3, now, null, null, null)], 1, null, true, now, "Current", TimeSpan.FromMinutes(5));
    }

    private static string CreateHumanToken(bool role = true, bool permission = true, string audience = "hexalith-eventstore")
        => new JwtSecurityTokenHandler().CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Issuer = "hexalith-dev",
            Audience = audience,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = "reader",
                ["eventstore:tenant"] = "ALL",
                ["eventstore:permission"] = new[] { role ? "admin:read" : "other", permission ? "admin:streams:activity:read" : "query:read" },
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(AuthenticationTestEnvironment.SigningKey)), SecurityAlgorithms.HmacSha256),
        });
}
