using System.Net;

using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

public sealed class CommandPreAdmissionAuthorizationEndpointTests
{
    [Fact]
    public async Task AuthorizeAsync_EvaluatesAdmissionStagesWithoutInvokingProcessor()
    {
        IDomainProcessor processor = Substitute.For<IDomainProcessor>();
        IAsyncDomainProcessor asyncProcessor = Substitute.For<IAsyncDomainProcessor>();
        IDomainServiceAdmissionStage stage = Substitute.For<IDomainServiceAdmissionStage>();
        stage.Name.Returns("test.authorization");
        _ = stage.EvaluateAsync(Arg.Any<DomainServiceAdmissionContext>(), Arg.Any<CancellationToken>())
            .Returns(DomainServiceAdmissionResult.Accepted());

        var services = new ServiceCollection();
        _ = services.AddKeyedSingleton("folders", processor);
        _ = services.AddKeyedSingleton("folders", asyncProcessor);
        _ = services.AddSingleton(stage);
        using ServiceProvider provider = services.BuildServiceProvider();

        DomainServiceAdmissionResult result = await DomainServiceRequestRouter.AuthorizeAsync(
            provider,
            CreateRequest(),
            TestContext.Current.CancellationToken);

        result.IsAccepted.ShouldBeTrue();
        await stage.Received(1).EvaluateAsync(Arg.Any<DomainServiceAdmissionContext>(), Arg.Any<CancellationToken>());
        await processor.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
        await asyncProcessor.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default, default);
    }

    [Fact]
    public async Task AuthorizeAsync_StopsOnFirstRejectedStageWithoutInvokingLaterStagesOrProcessor()
    {
        IDomainProcessor processor = Substitute.For<IDomainProcessor>();
        IDomainServiceAdmissionStage rejectingStage = Substitute.For<IDomainServiceAdmissionStage>();
        rejectingStage.Name.Returns("stage-1");
        _ = rejectingStage.EvaluateAsync(Arg.Any<DomainServiceAdmissionContext>(), Arg.Any<CancellationToken>())
            .Returns(DomainServiceAdmissionResult.Rejected([new StubRejectionEvent()]));

        IDomainServiceAdmissionStage secondStage = Substitute.For<IDomainServiceAdmissionStage>();
        secondStage.Name.Returns("stage-2");

        var services = new ServiceCollection();
        _ = services.AddKeyedSingleton("folders", processor);
        _ = services.AddSingleton(rejectingStage);
        _ = services.AddSingleton(secondStage);
        using ServiceProvider provider = services.BuildServiceProvider();

        DomainServiceAdmissionResult result = await DomainServiceRequestRouter.AuthorizeAsync(
            provider,
            CreateRequest(),
            TestContext.Current.CancellationToken);

        result.IsRejected.ShouldBeTrue();
        await rejectingStage.Received(1).EvaluateAsync(Arg.Any<DomainServiceAdmissionContext>(), Arg.Any<CancellationToken>());
        await secondStage.DidNotReceiveWithAnyArgs().EvaluateAsync(default!, default);
        await processor.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
    }

    [Fact]
    public void DomainServiceRoutes_IncludesCanonicalProcessAuthorizeRouteWithProcessPolicy()
    {
        EventStoreDomainServiceRoutes.TryGet(CommandPreAdmissionAuthorizationContract.MethodName, out EventStoreDomainServiceRoute? route)
            .ShouldBeTrue();
        route.ShouldNotBeNull();
        route.Route.ShouldBe(CommandPreAdmissionAuthorizationContract.Route);
        route.Operation.ShouldBe(EventStoreWorkloadOperations.DomainServiceProcess);
        route.Policy.ShouldBe(EventStoreDomainServicePolicies.Process);
    }

    [Fact]
    public void WorkloadAssertionHandler_RecognizesProcessAuthorizeInvocationTarget()
    {
        var uri = new Uri("http://127.0.0.1:3500/v1.0/invoke/folders/method/process/authorize");

        DomainServiceWorkloadAssertionHandler.TryGetDomainServiceTarget(uri, out string? appId, out EventStoreDomainServiceRoute? route)
            .ShouldBeTrue();
        appId.ShouldBe("folders");
        route.ShouldNotBeNull();
        route.Route.ShouldBe(CommandPreAdmissionAuthorizationContract.Route);
        route.Operation.ShouldBe(EventStoreWorkloadOperations.DomainServiceProcess);
    }

    [Fact]
    public void MapEventStoreDomainCommandAuthorization_MapsProtectedPostRoute()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        using WebApplication app = builder.Build();
        _ = app.MapEventStoreDomainCommandAuthorization();

        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(static source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, CommandPreAdmissionAuthorizationContract.Route, StringComparison.Ordinal));

        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.ShouldBe(["POST"]);
        endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>()
            .Select(static data => data.Policy)
            .ShouldBe([EventStoreDomainServicePolicies.Process]);
    }

    private static DomainServiceRequest CreateRequest()
        => new(
            new CommandEnvelope(
                MessageId: "01J00000000000000000000000",
                TenantId: "tenant-a",
                Domain: "folders",
                AggregateId: "folder-a",
                CommandType: "CreateFolderCommand",
                Payload: [123, 125],
                CorrelationId: "corr-pre-admission",
                CausationId: "corr-pre-admission",
                UserId: "user-a",
                Extensions: null),
            CurrentState: null);

    private sealed record StubRejectionEvent : Hexalith.EventStore.Contracts.Events.IRejectionEvent;
}
