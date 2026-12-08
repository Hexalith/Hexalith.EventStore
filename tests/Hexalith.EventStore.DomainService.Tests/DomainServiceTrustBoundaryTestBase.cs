using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Shared trust-boundary test host builder, token minters, and test doubles enabling independent
/// class-level parallelization across trust-boundary test suites.
/// </summary>
public abstract class DomainServiceTrustBoundaryTestBase
{
    private protected const string AppId = "sample";
    private protected const string Caller = "eventstore";
    private protected const string ChannelToken = "story-5-5-domain-channel-token";
    private protected const string Issuer = "hexalith-dev";
    private protected const string AuthorityIssuer = "https://identity.example.test/realms/hexalith";
    private protected static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    internal static async Task<WebApplication> StartAsync(
        string environmentName = "Development",
        Dictionary<string, string?>? settings = null,
        CapturingWidgetProcessor? processor = null,
        CapturingLoggerProvider? logs = null,
        Action<IServiceCollection>? configureServices = null,
        Action<WebApplication>? beforeSdk = null,
        CancellationToken cancellationToken = default)
    {
        CancellationToken effectiveCancellationToken = cancellationToken == default ? TestContext.Current.CancellationToken : cancellationToken;
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        _ = builder.WebHost.UseTestServer();
        var configuration = new Dictionary<string, string?>
        {
            [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            ["EventStore:DomainService:AppId"] = AppId,
            ["Authentication:JwtBearer:Issuer"] = Issuer,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = SigningKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
        };
        foreach (KeyValuePair<string, string?> setting in settings ?? [])
        {
            configuration[setting.Key] = setting.Value;
        }

        if (configuration.TryGetValue("Authentication:JwtBearer:Authority", out string? authority) && authority is not null)
        {
            _ = configuration.Remove("Authentication:JwtBearer:AllowedAlgorithms:0", out _);
            configuration["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256;
        }

        _ = builder.Configuration.AddInMemoryCollection(configuration);
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter(typeof(DomainServiceAdministratorAssertions).FullName, LogLevel.Debug);
        if (logs is not null)
        {
            _ = builder.Logging.AddProvider(logs);
        }

        _ = builder.AddEventStoreDomainService(typeof(WidgetAggregate).Assembly);
        // This suite isolates workload/channel/authority verification. Catalog admission has its
        // own real-HTTP, Dapr and mTLS positive/negative qualification fixture.
        builder.Services.AddScoped<IDomainRouteCatalogGuard, DomainRouteCatalogIsolatedGuard>();
        var readModelStore = new InMemoryReadModelStore();
        builder.Services.AddSingleton<IReadModelStore>(readModelStore);
        // Fault-only store overrides still need a local batch implementation for hosted cleanup.
        builder.Services.AddSingleton<IReadModelBatchStore>(services =>
            services.GetRequiredService<IReadModelStore>() as IReadModelBatchStore ?? readModelStore);
        builder.Services.AddEventStoreReadModelStore();
        if (processor is not null)
        {
            _ = builder.Services.AddKeyedSingleton<IDomainProcessor>("widget", processor);
            _ = builder.Services.AddKeyedSingleton<IAsyncDomainProcessor>("widget", processor);
        }

        configureServices?.Invoke(builder.Services);
        WebApplication app = builder.Build();
        beforeSdk?.Invoke(app);
        _ = app.UseEventStoreDomainService();
        try
        {
            await app.StartAsync(effectiveCancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return app;
    }

    private protected static HttpRequestMessage ProcessRequest(
        string? assertion,
        IReadOnlyList<string>? channelTokens = null,
        bool adminFlag = false,
        string adminFlagKey = "actor:globalAdmin",
        string correlationId = "corr-1")
    {
        Dictionary<string, string> extensions = new(StringComparer.Ordinal) { ["keep"] = "me" };
        if (adminFlag)
        {
            extensions[adminFlagKey] = "true";
        }

        var body = new DomainServiceRequest(
            new CommandEnvelope(
                MessageId: UniqueIdHelper.GenerateSortableUniqueStringId(),
                TenantId: "tenant-a",
                Domain: "widget",
                AggregateId: "widget-1",
                CommandType: nameof(CreateWidget),
                Payload: JsonSerializer.SerializeToUtf8Bytes(new CreateWidget()),
                CorrelationId: correlationId,
                CausationId: null,
                UserId: "acting-user",
                Extensions: extensions),
            CurrentState: null);
        var request = new HttpRequestMessage(HttpMethod.Post, "/process")
        {
            Content = JsonContent.Create(body, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, assertion, channelTokens ?? [ChannelToken]);
        return request;
    }

    private protected static HttpRequestMessage JsonPost(string route, string json)
        => new(HttpMethod.Post, route) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private protected static void AddInternalHeaders(HttpRequestMessage request, string? assertion, IReadOnlyList<string> channelTokens)
    {
        request.Headers.Add("X-Correlation-ID", "story-5-5-domain");
        if (channelTokens.Count > 0)
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, channelTokens);
        }

        if (assertion is not null)
        {
            request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, assertion);
        }
    }

    private protected static string Assertion(
        IReadOnlyCollection<string> operations,
        string audience = AppId,
        string caller = Caller,
        DateTime? issuedAt = null,
        TimeSpan? lifetime = null,
        string? signingKey = null,
        IReadOnlyDictionary<string, object>? extraClaims = null,
        DateTime? notBefore = null,
        string algorithm = SecurityAlgorithms.HmacSha256)
    {
        DateTime issued = issuedAt ?? DateTime.UtcNow;
        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = caller,
            [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operations.ToArray(),
            ["global_admin"] = "true",
            ["eventstore:tenant"] = "tenant-a",
        };
        foreach (KeyValuePair<string, object> claim in extraClaims ?? new Dictionary<string, object>())
        {
            claims[claim.Key] = claim.Value;
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            IssuedAt = issued,
            NotBefore = notBefore ?? issued,
            Expires = issued.Add(lifetime ?? TimeSpan.FromMinutes(2)),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? SigningKey)),
                algorithm),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private protected static string RsaAssertion(SecurityKey signingKey, IReadOnlyCollection<string> operations)
    {
        DateTime issued = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = AuthorityIssuer,
            Audience = AppId,
            IssuedAt = issued,
            NotBefore = issued,
            Expires = issued.AddMinutes(5),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = Caller,
                [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operations.ToArray(),
            },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    internal sealed class CapturingWidgetProcessor : IDomainProcessor, IAsyncDomainProcessor
    {
        private readonly ConcurrentQueue<CommandEnvelope> _commands = new();

        public IReadOnlyCollection<CommandEnvelope> Commands => [.. _commands];

        public void Clear() => _commands.Clear();

        public Task<DomainResult> ProcessAsync(CommandEnvelope command, object? currentState)
            => ProcessAsync(command, currentState, CancellationToken.None);

        public Task<DomainResult> ProcessAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(command);
            _commands.Enqueue(command);
            return Task.FromResult(DomainResult.Success(new IEventPayload[] { new WidgetCreated() }));
        }
    }

    private protected sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private protected sealed class DelegateVerifier(Func<DomainServiceAdministratorClaim, bool> verify) : IDomainServiceAdministratorVerifier
    {
        public Task<bool> IsCurrentGlobalAdministratorAsync(DomainServiceAdministratorClaim claim, CancellationToken cancellationToken)
            => Task.FromResult(verify(claim));
    }

    private protected sealed class UnavailableConfigurationManager : BaseConfigurationManager, IConfigurationManager<OpenIdConnectConfiguration>
    {
        /// <inheritdoc />
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        /// <inheritdoc />
        public override Task<BaseConfiguration> GetBaseConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        /// <inheritdoc />
        public override void RequestRefresh()
        {
        }
    }

    internal sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _messages = new();
        private readonly ConcurrentQueue<(EventId EventId, LogLevel Level, string Message, string? TraceId)> _entries = new();

        /// <summary>Gets emitted event metadata and the active trace identifier at logging time.</summary>
        public IReadOnlyCollection<(EventId EventId, LogLevel Level, string Message, string? TraceId)> Entries => [.. _entries];

        public IReadOnlyCollection<string> Messages => [.. _messages];

        public void Clear()
        {
            _messages.Clear();
            _entries.Clear();
        }

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(_messages, _entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages, ConcurrentQueue<(EventId EventId, LogLevel Level, string Message, string? TraceId)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                string message = formatter(state, exception) + (exception is null ? string.Empty : " | " + exception);
                messages.Enqueue(message);
                entries.Enqueue((eventId, logLevel, message, Activity.Current?.TraceId.ToString()));
            }
        }
    }
}
