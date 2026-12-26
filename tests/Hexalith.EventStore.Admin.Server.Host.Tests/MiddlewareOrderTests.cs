using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using ByteAether.Ulid;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Host.Middleware;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Host.Tests;

/// <summary>
/// Verifies middleware ordering and AD-32 correlation ID handling in the real Admin Server Host pipeline.
/// </summary>
public class MiddlewareOrderTests : IClassFixture<MiddlewareOrderTests.AuthTestFactory>, IDisposable
{
    private const string StreamsPath = "/api/v1/admin/streams/GetRecentlyActiveStreams";
    private const string CanonicalUlid = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string SecondCanonicalUlid = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
    private const string GuidToken = "c9b14556-119c-4917-bbc4-5a92e2cc7a28";

    private readonly AuthTestFactory _factory;
    private readonly HttpClient _client;

    /// <summary>
    /// Initializes a new instance of the <see cref="MiddlewareOrderTests"/> class.
    /// </summary>
    /// <param name="factory">The shared Admin Server Host test factory.</param>
    public MiddlewareOrderTests(AuthTestFactory factory)
    {
        _factory = factory;
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Unauthenticated_Request_Returns401()
    {
        // No auth header -> 401.
        // Route renamed in 48d5126e: the stream list endpoint is now
        // /api/v1/admin/streams/GetRecentlyActiveStreams (was bare /api/v1/admin/streams).
        using HttpResponseMessage response = await _client.GetAsync(
            StreamsPath,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        string correlation = ExtractSingleCorrelationHeader(response);
        AssertCanonicalUlid(correlation);

        using JsonDocument denial = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        denial.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlation);
    }

    [Fact]
    public async Task Authenticated_AdminRole_Returns200()
    {
        using HttpRequestMessage request = CreateAuthenticatedRequest();

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string correlation = ExtractSingleCorrelationHeader(response);
        AssertCanonicalUlid(correlation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Request_WithCanonicalUlid_PreservesCorrelationIdVerbatim(bool authenticated)
    {
        using HttpRequestMessage request = authenticated
            ? CreateAuthenticatedRequest()
            : new HttpRequestMessage(HttpMethod.Get, StreamsPath);
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, CanonicalUlid);

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(authenticated ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
        ExtractSingleCorrelationHeader(response).ShouldBe(CanonicalUlid);

        if (!authenticated)
        {
            using JsonDocument denial = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            denial.RootElement.GetProperty("correlationId").GetString().ShouldBe(CanonicalUlid);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Request_WithGuidToken_PreservesCorrelationIdVerbatim(bool authenticated)
    {
        using HttpRequestMessage request = authenticated
            ? CreateAuthenticatedRequest()
            : new HttpRequestMessage(HttpMethod.Get, StreamsPath);
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, GuidToken);

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(authenticated ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
        ExtractSingleCorrelationHeader(response).ShouldBe(GuidToken);

        if (!authenticated)
        {
            using JsonDocument denial = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            denial.RootElement.GetProperty("correlationId").GetString().ShouldBe(GuidToken);
        }
    }

    [Fact]
    public async Task Authenticated_Request_WithMaxLength128Token_PreservesCorrelationIdVerbatim()
    {
        string boundaryToken = "trace-" + new string('A', CorrelationIdMiddleware.MaxIdentifierLength - 6);
        boundaryToken.Length.ShouldBe(CorrelationIdMiddleware.MaxIdentifierLength);

        using HttpRequestMessage request = CreateAuthenticatedRequest();
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, boundaryToken);

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ExtractSingleCorrelationHeader(response).ShouldBe(boundaryToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task Request_WithBlankOrWhitespaceCorrelationId_ReplacesWithCanonicalUlid(string blankValue)
    {
        using HttpRequestMessage request = CreateAuthenticatedRequest();
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, blankValue).ShouldBeTrue();

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string correlation = ExtractSingleCorrelationHeader(response);
        correlation.ShouldNotBe(blankValue);
        AssertCanonicalUlid(correlation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Request_WithDuplicateCorrelationIdHeaders_ReplacesWithCanonicalUlid(bool authenticated)
    {
        using HttpRequestMessage request = authenticated
            ? CreateAuthenticatedRequest()
            : new HttpRequestMessage(HttpMethod.Get, StreamsPath);
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, CanonicalUlid).ShouldBeTrue();
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, SecondCanonicalUlid).ShouldBeTrue();

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(authenticated ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
        string correlation = ExtractSingleCorrelationHeader(response);
        correlation.ShouldNotBe(CanonicalUlid);
        correlation.ShouldNotBe(SecondCanonicalUlid);
        AssertCanonicalUlid(correlation);

        if (!authenticated)
        {
            using JsonDocument denial = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            denial.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlation);
        }
    }

    [Fact]
    public async Task Authenticated_Request_WithOversized129CharCorrelationId_ReplacesWithCanonicalUlid()
    {
        string oversized = new('a', CorrelationIdMiddleware.MaxIdentifierLength + 1);
        oversized.Length.ShouldBe(129);

        using HttpRequestMessage request = CreateAuthenticatedRequest();
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, oversized);

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string correlation = ExtractSingleCorrelationHeader(response);
        correlation.ShouldNotBe(oversized);
        AssertCanonicalUlid(correlation);
    }

    [Theory]
    [InlineData("café-123")]
    [InlineData("has space")]
    [InlineData(" leading-id")]
    [InlineData("trailing-id ")]
    [InlineData("bad_underscore")]
    [InlineData("bad/slash")]
    [InlineData("bad.dot")]
    [InlineData("trace:123")]
    [InlineData("bad;semi")]
    [InlineData("bad\tvalue")]
    [InlineData("bad\nvalue")]
    [InlineData($"{CanonicalUlid},{SecondCanonicalUlid}")]
    [InlineData("first-id, second-id")]
    public async Task Request_WithMalformedCorrelationId_ReplacesWithCanonicalUlid(string malformed)
    {
        CorrelationIdGrammar.IsValid(malformed).ShouldBeFalse();

        using HttpRequestMessage request = CreateAuthenticatedRequest();
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, malformed).ShouldBeTrue();

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string correlation = ExtractSingleCorrelationHeader(response);
        correlation.ShouldNotBe(malformed);
        AssertCanonicalUlid(correlation);
    }

    [Theory]
    [InlineData(CanonicalUlid)]
    [InlineData(null)]
    public async Task OnStarting_RestoresCorrelationId_WhenDownstreamClearsResponseHeaders(string? suppliedId)
    {
        string? observedContextCorrelation = null;
        bool headersClearedInDownstream = false;

        await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                _ = services.AddScoped(sp =>
                {
                    IHttpContextAccessor accessor = sp.GetRequiredService<IHttpContextAccessor>();
                    IStreamQueryService service = Substitute.For<IStreamQueryService>();
                    _ = service.GetRecentlyActiveStreamsAsync(
                            Arg.Any<string?>(),
                            Arg.Any<string?>(),
                            Arg.Any<int>(),
                            Arg.Any<CancellationToken>())
                        .Returns(_ =>
                        {
                            HttpContext context = accessor.HttpContext.ShouldNotBeNull();
                            observedContextCorrelation = context.Items[CorrelationIdMiddleware.HttpContextKey]
                                .ShouldBeOfType<string>();
                            context.Response.Headers.Clear();
                            headersClearedInDownstream = !context.Response.Headers
                                .ContainsKey(CorrelationIdMiddleware.HeaderName);
                            return new PagedResult<StreamSummary>([], 0, null);
                        });
                    return service;
                });
            }));
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = CreateAuthenticatedRequest();
        if (suppliedId is not null)
        {
            request.Headers.Add(CorrelationIdMiddleware.HeaderName, suppliedId);
        }

        using HttpResponseMessage response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        headersClearedInDownstream.ShouldBeTrue();
        string restored = ExtractSingleCorrelationHeader(response);
        restored.ShouldBe(observedContextCorrelation);
        if (suppliedId is not null)
        {
            restored.ShouldBe(suppliedId);
        }
        else
        {
            AssertCanonicalUlid(restored);
        }
    }

    [Theory]
    [InlineData(CanonicalUlid)]
    [InlineData(null)]
    public async Task OnStarting_RestoresCorrelationId_WhenExceptionHandlerClearsResponseHeaders(string? suppliedId)
    {
        const string sentinelHeader = "X-Test-Cleared";
        string? observedContextCorrelation = null;

        await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                ServiceDescriptor? existing = services
                    .FirstOrDefault(d => d.ServiceType == typeof(IClaimsTransformation));
                if (existing is not null)
                {
                    _ = services.Remove(existing);
                }

                _ = services.AddScoped(sp =>
                {
                    IHttpContextAccessor accessor = sp.GetRequiredService<IHttpContextAccessor>();
                    IClaimsTransformation transformation = Substitute.For<IClaimsTransformation>();
                    _ = transformation.TransformAsync(Arg.Any<ClaimsPrincipal>())
                        .Returns<Task<ClaimsPrincipal>>(_ =>
                        {
                            HttpContext context = accessor.HttpContext.ShouldNotBeNull();
                            observedContextCorrelation = context.Items[CorrelationIdMiddleware.HttpContextKey]
                                .ShouldBeOfType<string>();
                            context.Response.Headers[sentinelHeader] = "before-exception";
                            throw new InvalidOperationException("Synthetic unhandled pipeline failure.");
                        });
                    return transformation;
                });
            }));
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = CreateAuthenticatedRequest();
        if (suppliedId is not null)
        {
            request.Headers.Add(CorrelationIdMiddleware.HeaderName, suppliedId);
        }

        using HttpResponseMessage response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Headers.Contains(sentinelHeader).ShouldBeFalse();
        string restored = ExtractSingleCorrelationHeader(response);
        restored.ShouldBe(observedContextCorrelation);
        if (suppliedId is not null)
        {
            restored.ShouldBe(suppliedId);
        }
        else
        {
            AssertCanonicalUlid(restored);
        }
    }

    [Theory]
    [InlineData("/api/v1/admin/storage/overview?tenantId=all", false)]
    [InlineData("/api/v1/admin/storage/overview", true)]
    [InlineData("/api/v1/admin/storage/hot-streams?tenantId=all", false)]
    [InlineData("/api/v1/admin/storage/snapshot-policies?tenantId=all", false)]
    [InlineData("/api/v1/admin/storage/compaction-jobs?tenantId=all", false)]
    public async Task StorageEndpoints_PreserveCanonicalUlidCorrelationIdVerbatim(string path, bool platformScope)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(
            new Claim("sub", "admin-user"),
            new Claim("eventstore:tenant", "all"),
            new Claim("eventstore:permission", "admin:read")));
        if (platformScope)
        {
            request.Headers.Add("X-Hexalith-Scope", "platform:eventstore-admin");
        }

        request.Headers.Add(CorrelationIdMiddleware.HeaderName, CanonicalUlid);

        using HttpResponseMessage response = await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ExtractSingleCorrelationHeader(response).ShouldBe(CanonicalUlid);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static HttpRequestMessage CreateAuthenticatedRequest()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, StreamsPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(
            new Claim("sub", "admin-user"),
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim("eventstore:permission", "admin:read")));
        request.Headers.Add("X-Hexalith-Scope", "platform:eventstore-admin");
        return request;
    }

    private static string ExtractSingleCorrelationHeader(HttpResponseMessage response)
    {
        response.Headers.Contains(CorrelationIdMiddleware.HeaderName).ShouldBeTrue();
        return response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).ShouldHaveSingleItem();
    }

    private static void AssertCanonicalUlid(string value)
    {
        value.Length.ShouldBe(26);
        CorrelationIdGrammar.IsValid(value).ShouldBeTrue();
        CorrelationIdMiddleware.IsValidIdentifier(value).ShouldBeTrue();
        Ulid.TryParse(value, null, out Ulid parsed).ShouldBeTrue();
        parsed.ToString().ShouldBe(value);
    }

    /// <summary>
    /// Factory that replaces the DAPR client and domain services with mocks for middleware verification.
    /// </summary>
    public class AuthTestFactory : CompatibilityHostFactory
    {
        /// <inheritdoc/>
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            _ = builder.ConfigureServices(services =>
            {
                // Replace DaprClient with mock
                ServiceDescriptor? daprDescriptor = services
                    .FirstOrDefault(d => d.ServiceType == typeof(DaprClient));
                if (daprDescriptor is not null)
                {
                    _ = services.Remove(daprDescriptor);
                }

                _ = services.AddSingleton(Substitute.For<DaprClient>());

                // Override DAPR-backed services with mocks
                _ = services.AddScoped(sp =>
                {
                    IStreamQueryService service = Substitute.For<IStreamQueryService>();
                    _ = service.GetRecentlyActiveStreamsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                        .Returns(new PagedResult<StreamSummary>(
                        [
                            new StreamSummary(
                                "test-tenant",
                                "test-domain",
                                "middleware-test-aggregate",
                                7,
                                DateTimeOffset.Parse("2026-03-21T12:00:00+00:00"),
                                7,
                                false,
                                StreamStatus.Active),
                        ],
                        1,
                        null));

                    return service;
                });
                _ = services.AddScoped(_ => Substitute.For<IProjectionQueryService>());
                _ = services.AddScoped(_ => Substitute.For<IProjectionCommandService>());
                _ = services.AddScoped(_ => Substitute.For<ITypeCatalogService>());
                _ = services.AddScoped(_ => Substitute.For<IHealthQueryService>());
                _ = services.AddScoped(sp =>
                {
                    _ = sp;
                    IStorageQueryService service = Substitute.For<IStorageQueryService>();
                    _ = service.GetStorageOverviewAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
                        .Returns(new StorageOverview(0, null, [], 0, StorageIndexStatus.Empty));
                    return service;
                });
                _ = services.AddScoped(_ => Substitute.For<IStorageCommandService>());
                _ = services.AddScoped(_ => Substitute.For<IDeadLetterQueryService>());
                _ = services.AddScoped(_ => Substitute.For<IDeadLetterCommandService>());
                _ = services.AddScoped(_ => Substitute.For<ITenantQueryService>());
            });
        }
    }

    private static string CreateToken(params Claim[] claims)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "hexalith-dev",
            Audience = "hexalith-eventstore",
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(30),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuthenticationTestEnvironment.SigningKey)),
                SecurityAlgorithms.HmacSha256Signature),
        };

        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }
}
