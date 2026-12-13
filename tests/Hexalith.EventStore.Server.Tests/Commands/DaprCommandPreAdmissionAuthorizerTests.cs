using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

public sealed class DaprCommandPreAdmissionAuthorizerTests
{
    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Options_DefaultToRequiringFoldersDomain()
    {
        var options = new CommandPreAdmissionAuthorizationOptions();

        options.IsRequired("folders").ShouldBeTrue();
        options.IsRequired("FOLDERS").ShouldBeTrue();
        options.IsRequired("orders").ShouldBeFalse();
        options.RequireForAllDomains.ShouldBeFalse();
        options.TimeoutSeconds.ShouldBe(10);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(121)]
    public void ValidateOptions_RejectsOutOfRangeTimeout(int timeoutSeconds)
    {
        var validator = new ValidateCommandPreAdmissionAuthorizationOptions();
        var options = new CommandPreAdmissionAuthorizationOptions { TimeoutSeconds = timeoutSeconds };

        validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void ValidateOptions_RejectsBlankRequiredDomain()
    {
        var validator = new ValidateCommandPreAdmissionAuthorizationOptions();
        var options = new CommandPreAdmissionAuthorizationOptions
        {
            RequiredDomains = new HashSet<string>(["folders", " "], StringComparer.OrdinalIgnoreCase),
        };

        validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public async Task AuthorizeAsync_SkipsNonRequiredDomainWithoutInvokingDapr()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(daprClient, client, resolver);

        SubmitCommand command = CreateCommand(domain: "orders");

        await authorizer.AuthorizeAsync(command, TestContext.Current.CancellationToken);

        handler.CallCount.ShouldBe(0);
        await resolver.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task AuthorizeAsync_AllowedResponseSucceedsAndSendsVerifiableHumanAuthorityReceipt()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        DomainServiceRequest? capturedRequest = null;
        Uri? capturedUri = null;
        using var handler = new MockHttpMessageHandler(request =>
        {
            capturedUri = request.RequestUri;
            string body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            capturedRequest = JsonSerializer.Deserialize<DomainServiceRequest>(body, JsonSerializerOptions.Web);
            var response = new HttpResponseMessage(HttpStatusCode.NoContent);
            response.Headers.TryAddWithoutValidation(
                CommandPreAdmissionAuthorizationContract.DecisionHeaderName,
                CommandPreAdmissionAuthorizationContract.AllowedDecisionValue).ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        IDomainServiceResolver resolver = CreateFoldersResolver();
        IConfiguration configuration = CreateConfiguration(SigningKey);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(daprClient, client, resolver, configuration: configuration);

        SubmitCommand command = CreateCommand(
            domain: "folders",
            humanAuthority: new HumanAuthoritySource("tenant-a", "user-a", ["folders:create"]));

        await authorizer.AuthorizeAsync(command, TestContext.Current.CancellationToken);

        handler.CallCount.ShouldBe(1);
        capturedUri.ShouldNotBeNull();
        capturedUri.AbsolutePath.ShouldEndWith("/v1.0/invoke/folders/method/process/authorize");
        capturedRequest.ShouldNotBeNull();
        capturedRequest.CurrentState.ShouldBeNull();
        capturedRequest.Command.TenantId.ShouldBe("tenant-a");
        capturedRequest.Command.Domain.ShouldBe("folders");
        capturedRequest.HumanAuthorityReceipt.ShouldNotBeNullOrWhiteSpace();
        HumanAuthorityReceiptCodec.TryVerify(
            capturedRequest.HumanAuthorityReceipt,
            capturedRequest.Command,
            SigningKey,
            DateTimeOffset.UtcNow,
            out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
        claims.ShouldNotBeNull();
        claims.Tenant.ShouldBe("tenant-a");
        claims.Subject.ShouldBe("user-a");
        claims.Permissions.ShouldContain("folders:create");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 401)]
    [InlineData(HttpStatusCode.Forbidden, 403)]
    [InlineData(HttpStatusCode.NotFound, 404)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 503)]
    public async Task AuthorizeAsync_ExactSafeDenialPreservesStatusWithoutReadingBody(
        HttpStatusCode status,
        int expectedStatusCode)
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var unreadableBody = new UnreadableAuthorizationBodyContent();
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(status)
            {
                Content = unreadableBody,
                ReasonPhrase = "Sensitive downstream reason that must not leak",
            };
            response.Headers.TryAddWithoutValidation(
                CommandPreAdmissionAuthorizationContract.DenialHeaderName,
                CommandPreAdmissionAuthorizationContract.DenialHeaderValue).ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(
            daprClient,
            client,
            CreateFoldersResolver(),
            configuration: CreateConfiguration(SigningKey));

        SubmitCommand command = CreateCommand(
            domain: "folders",
            humanAuthority: new HumanAuthoritySource("tenant-a", "user-a", ["folders:create"]));

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(command, TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(expectedStatusCode);
        denial.InnerException.ShouldBeNull();
        unreadableBody.ReadAttempts.ShouldBe(0);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, null, null, false)]
    [InlineData(HttpStatusCode.OK, "allowed-v2", null, false)]
    [InlineData(HttpStatusCode.NoContent, "ALLOWED-V1", null, false)]
    [InlineData(HttpStatusCode.NoContent, "allowed-v1", "allowed-v1", false)]
    [InlineData(HttpStatusCode.NoContent, "allowed-v1", null, true)]
    [InlineData(HttpStatusCode.NotFound, null, null, false)]
    [InlineData(HttpStatusCode.Forbidden, null, null, false)]
    [InlineData(HttpStatusCode.InternalServerError, null, null, false)]
    [InlineData(HttpStatusCode.BadGateway, null, null, false)]
    public async Task AuthorizeAsync_UnrecognizedOrMissingDecisionHeaderFailsClosedAs503(
        HttpStatusCode status,
        string? firstDecision,
        string? secondDecision,
        bool onContentHeader)
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var unreadableBody = new UnreadableAuthorizationBodyContent();
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = unreadableBody };
            if (firstDecision is not null)
            {
                HttpHeaders headers = onContentHeader ? response.Content.Headers : response.Headers;
                string[] values = secondDecision is null ? [firstDecision] : [firstDecision, secondDecision];
                headers.TryAddWithoutValidation(CommandPreAdmissionAuthorizationContract.DecisionHeaderName, values).ShouldBeTrue();
            }

            return response;
        });
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(
            daprClient,
            client,
            CreateFoldersResolver(),
            configuration: CreateConfiguration(SigningKey));

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(CreateCommand(domain: "folders"), TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
        unreadableBody.ReadAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task AuthorizeAsync_MissingSigningKeyWhenHumanAuthorityPresentFailsClosedAs503()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(
            daprClient,
            client,
            CreateFoldersResolver(),
            configuration: new ConfigurationBuilder().Build());

        SubmitCommand command = CreateCommand(
            domain: "folders",
            humanAuthority: new HumanAuthoritySource("tenant-a", "user-a", ["folders:create"]));

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(command, TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
        handler.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AuthorizeAsync_OversizedHumanAuthorityFailsClosedAs503WithoutCallingDomainService()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(
            daprClient,
            client,
            CreateFoldersResolver(),
            configuration: CreateConfiguration(SigningKey));

        SubmitCommand command = CreateCommand(
            domain: "folders",
            humanAuthority: new HumanAuthoritySource("tenant-a", "user-a", [new string('p', HumanAuthorityReceiptCodec.MaxReceiptLength)]));

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(command, TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
        handler.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AuthorizeAsync_UnresolvedDomainServiceFailsClosedAs503()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        _ = resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((DomainServiceRegistration?)null);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(daprClient, client, resolver);

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(CreateCommand(domain: "folders"), TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
        handler.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AuthorizeAsync_MissingDaprClientFailsClosedAs503()
    {
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(client);
        var authorizer = new DaprCommandPreAdmissionAuthorizer(
            daprClient: null,
            factory,
            CreateFoldersResolver(),
            Options.Create(new CommandPreAdmissionAuthorizationOptions()),
            Options.Create(new DomainServiceOptions()),
            TimeProvider.System,
            NullLogger<DaprCommandPreAdmissionAuthorizer>.Instance);

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(CreateCommand(domain: "folders"), TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
        handler.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AuthorizeAsync_TransportFailureFailsClosedAs503()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var handler = new MockHttpMessageHandler(_ => throw new HttpRequestException("Sidecar down."));
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(daprClient, client, CreateFoldersResolver());

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => authorizer.AuthorizeAsync(CreateCommand(domain: "folders"), TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(503);
    }

    [Fact]
    public async Task AuthorizeAsync_CallerCancellationPropagatesOperationCanceledException()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var handler = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var client = new HttpClient(handler);
        DaprCommandPreAdmissionAuthorizer authorizer = CreateAuthorizer(daprClient, client, CreateFoldersResolver());

        await Should.ThrowAsync<OperationCanceledException>(
            () => authorizer.AuthorizeAsync(CreateCommand(domain: "folders"), cts.Token));
    }

    private static DaprCommandPreAdmissionAuthorizer CreateAuthorizer(
        DaprClient daprClient,
        HttpClient httpClient,
        IDomainServiceResolver resolver,
        CommandPreAdmissionAuthorizationOptions? options = null,
        IConfiguration? configuration = null)
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(httpClient);
        return new DaprCommandPreAdmissionAuthorizer(
            daprClient,
            factory,
            resolver,
            Options.Create(options ?? new CommandPreAdmissionAuthorizationOptions()),
            Options.Create(new DomainServiceOptions()),
            TimeProvider.System,
            NullLogger<DaprCommandPreAdmissionAuthorizer>.Instance,
            configuration);
    }

    private static IDomainServiceResolver CreateFoldersResolver()
    {
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        _ = resolver.ResolveAsync("tenant-a", "folders", "v1", Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("folders", "process", "tenant-a", "folders", "v1"));
        return resolver;
    }

    private static IConfiguration CreateConfiguration(string signingKey)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:HumanAuthorityReceipt:SigningKey"] = signingKey,
            })
            .Build();

    private static SubmitCommand CreateCommand(
        string domain = "folders",
        HumanAuthoritySource? humanAuthority = null)
        => new(
            MessageId: "01J00000000000000000000000",
            Tenant: "tenant-a",
            Domain: domain,
            AggregateId: "folder-a",
            CommandType: "CreateFolderCommand",
            Payload: [123, 125],
            CorrelationId: "corr-pre-admission",
            UserId: "user-a",
            IdempotencyKey: "opaque-key-must-not-leak")
        {
            HumanAuthority = humanAuthority,
        };

    private sealed class UnreadableAuthorizationBodyContent : HttpContent
    {
        public int ReadAttempts { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            ReadAttempts++;
            throw new InvalidOperationException("Authorization denial response body must never be read.");
        }

        protected override Task<Stream> CreateContentReadStreamAsync()
        {
            ReadAttempts++;
            throw new InvalidOperationException("Authorization denial response body must never be read.");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
