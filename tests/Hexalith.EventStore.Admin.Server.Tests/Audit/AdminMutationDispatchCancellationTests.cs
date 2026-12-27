using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

/// <summary>Exercises cancellation boundaries on the production Dapr HTTP dispatch paths.</summary>
public sealed class AdminMutationDispatchCancellationTests
{
    /// <summary>Only a pre-dispatch cancellation can be classified as caller cancellation.</summary>
    [Theory]
    [InlineData("projection")]
    [InlineData("storage")]
    [InlineData("dead-letter")]
    public async Task CallerCancellationAfterDispatchLeavesOutcomeIndeterminateAsync(string service)
    {
        using var caller = new CancellationTokenSource();
        using var handler = new CancelAfterDispatchHandler(caller);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(Arg.Any<string>()).Returns(client);
        using var dapr = Substitute.For<DaprClient>();
        _ = dapr.CreateInvokeMethodRequest(HttpMethod.Post, Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => new HttpRequestMessage(HttpMethod.Post, "http://localhost"));
        var options = Options.Create(new AdminServerOptions());
        var auth = new NullAdminAuthContext();
        Task<AdminOperationResult> InvokeAsync() => service switch
        {
            "projection" => new DaprProjectionCommandService(dapr, factory, options, auth, NullLogger<DaprProjectionCommandService>.Instance)
                .PauseProjectionAsync("tenant-a", "orders", caller.Token),
            "storage" => new DaprStorageCommandService(dapr, factory, options, auth, NullLogger<DaprStorageCommandService>.Instance)
                .CreateSnapshotAsync("tenant-a", "orders", "order-1", caller.Token),
            _ => new DaprDeadLetterCommandService(dapr, factory, options, auth, NullLogger<DaprDeadLetterCommandService>.Instance)
                .RetryDeadLettersAsync("tenant-a", ["message-1"], caller.Token),
        };

        AdminOperationResult result = await InvokeAsync();
        handler.Commits.ShouldBe(1);
        var outcome = AdminMutationAuditInvocation.ClassifyOperationResult("op", result, new OkResult(), false, null);
        outcome.TargetState.ShouldBe(AdminAuditState.Indeterminate);
        outcome.CachedOutcome.HttpStatusCode.ShouldBe(202);
        _ = await Should.ThrowAsync<OperationCanceledException>(InvokeAsync);
        handler.Commits.ShouldBe(1);
    }
}
