using Hexalith.EventStore.Server.Pipeline;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Pipeline;

/// <summary>
/// Unit tests for the EventStore-owned request pipeline dispatcher and DI builder.
/// </summary>
public sealed class RequestDispatcherTests
{
    [Fact]
    public async Task SendAsync_MultipleOpenAndClosedBehaviors_ExecutesInRegistrationOrder()
    {
        List<string> trace = [];
        var services = new ServiceCollection();
        _ = services.AddSingleton(trace);
        _ = services.AddEventStoreRequestPipeline(pipeline =>
        {
            _ = pipeline.AddRequestHandler<EchoRequest, EchoResponse, EchoRequestHandler>();
            _ = pipeline.AddOpenBehavior(typeof(OuterTrackingBehavior<,>));
            _ = pipeline.AddOpenBehavior(typeof(InnerTrackingBehavior<,>));
            _ = pipeline.AddBehavior<EchoRequest, EchoResponse, EchoOnlyBehavior>();
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        EchoResponse response = await dispatcher.SendAsync(new EchoRequest("hello"), TestContext.Current.CancellationToken);

        response.Value.ShouldBe("handled:hello");
        trace.ShouldBe([
            "outer:enter",
            "inner:enter",
            "echo-only:enter",
            "handler:hello",
            "echo-only:exit",
            "inner:exit",
            "outer:exit",
        ]);
    }

    [Fact]
    public async Task SendAsync_ClosedBehaviorForOtherRequestType_DoesNotRunForUnrelatedRequest()
    {
        List<string> trace = [];
        var services = new ServiceCollection();
        _ = services.AddSingleton(trace);
        _ = services.AddEventStoreRequestPipeline(pipeline =>
        {
            _ = pipeline.AddRequestHandler<EchoRequest, EchoResponse, EchoRequestHandler>();
            _ = pipeline.AddRequestHandler<SecondaryRequest, SecondaryResponse, SecondaryRequestHandler>();
            _ = pipeline.AddOpenBehavior(typeof(OuterTrackingBehavior<,>));
            _ = pipeline.AddBehavior<EchoRequest, EchoResponse, EchoOnlyBehavior>();
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        SecondaryResponse response = await dispatcher.SendAsync(new SecondaryRequest(42), TestContext.Current.CancellationToken);

        response.Number.ShouldBe(84);
        trace.ShouldBe([
            "outer:enter",
            "secondary-handler:42",
            "outer:exit",
        ]);
    }

    [Fact]
    public async Task SendAsync_OuterBehaviorShortCircuits_InnerBehaviorsAndHandlerDoNotRun()
    {
        List<string> trace = [];
        var services = new ServiceCollection();
        _ = services.AddSingleton(trace);
        _ = services.AddEventStoreRequestPipeline(pipeline =>
        {
            _ = pipeline.AddRequestHandler<EchoRequest, EchoResponse, EchoRequestHandler>();
            _ = pipeline.AddOpenBehavior(typeof(ShortCircuitBehavior<,>));
            _ = pipeline.AddOpenBehavior(typeof(InnerTrackingBehavior<,>));
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => dispatcher.SendAsync(new EchoRequest("blocked"), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("short-circuited");
        trace.ShouldBe(["short-circuit"]);
    }

    [Fact]
    public async Task SendAsync_OuterBehaviorShortCircuits_DoesNotResolveOrConstructTerminalHandler()
    {
        List<string> trace = [];
        int handlerConstructions = 0;
        var services = new ServiceCollection();
        _ = services.AddSingleton(trace);
        _ = services.AddTransient<IRequestHandler<EchoRequest, EchoResponse>>(_ =>
        {
            handlerConstructions++;
            throw new InvalidOperationException("Handler must not be constructed when short-circuited.");
        });
        _ = services.AddEventStoreRequestPipeline(pipeline =>
            pipeline.AddOpenBehavior(typeof(ShortCircuitBehavior<,>)));

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => dispatcher.SendAsync(new EchoRequest("blocked"), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("short-circuited");
        handlerConstructions.ShouldBe(0);
        trace.ShouldBe(["short-circuit"]);
    }

    [Fact]
    public async Task SendAsync_MissingHandler_ExecutesOuterBehaviorsBeforeThrowing()
    {
        List<string> trace = [];
        var services = new ServiceCollection();
        _ = services.AddSingleton(trace);
        _ = services.AddEventStoreRequestPipeline(pipeline =>
            pipeline.AddOpenBehavior(typeof(OuterTrackingBehavior<,>)));

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => dispatcher.SendAsync(new EchoRequest("missing"), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain(nameof(EchoRequest));
        trace.ShouldBe(["outer:enter"]);
    }

    [Fact]
    public async Task SendAsync_BehaviorCallsDefaultNext_PreservesOuterAndLinkedCancellationTokens()
    {
        using var outerCts = new CancellationTokenSource();
        CancellationToken observedByHandler = default;
        bool canceledWhileHandling = false;
        var services = new ServiceCollection();
        _ = services.AddSingleton<Action<CancellationToken>>(token =>
        {
            observedByHandler = token;
            outerCts.Cancel();
            canceledWhileHandling = token.IsCancellationRequested;
        });
        _ = services.AddEventStoreRequestPipeline(pipeline =>
        {
            _ = pipeline.AddRequestHandler<TokenProbeRequest, string, TokenProbeHandler>();
            _ = pipeline.AddOpenBehavior(typeof(LinkedTokenBehavior<,>));
            _ = pipeline.AddOpenBehavior(typeof(DefaultNextBehavior<,>));
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        string result = await dispatcher.SendAsync(new TokenProbeRequest(), outerCts.Token);

        result.ShouldBe("ok");
        observedByHandler.CanBeCanceled.ShouldBeTrue();
        observedByHandler.ShouldNotBe(CancellationToken.None);
        observedByHandler.ShouldNotBe(outerCts.Token);
        canceledWhileHandling.ShouldBeTrue();
    }

    [Fact]
    public async Task SendAsync_MissingHandler_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        _ = services.AddEventStoreRequestPipeline();

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => dispatcher.SendAsync(new EchoRequest("missing"), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain(nameof(EchoRequest));
    }

    [Fact]
    public async Task SendAsync_NullRequest_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();
        _ = services.AddEventStoreRequestPipeline();

        await using ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher dispatcher = provider.GetRequiredService<IRequestDispatcher>();

        _ = await Should.ThrowAsync<ArgumentNullException>(
            () => dispatcher.SendAsync<EchoResponse>(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SendAsync_ScopedDependency_ResolvesWithinCurrentRequestScope()
    {
        var services = new ServiceCollection();
        _ = services.AddScoped<ScopedCorrelationToken>();
        _ = services.AddEventStoreRequestPipeline(pipeline =>
            pipeline.AddRequestHandler<ScopedProbeRequest, Guid, ScopedProbeHandler>());

        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });

        Guid firstId;
        using (IServiceScope scope1 = provider.CreateScope())
        {
            IRequestDispatcher dispatcher = scope1.ServiceProvider.GetRequiredService<IRequestDispatcher>();
            firstId = await dispatcher.SendAsync(new ScopedProbeRequest(), TestContext.Current.CancellationToken);
            firstId.ShouldBe(scope1.ServiceProvider.GetRequiredService<ScopedCorrelationToken>().Id);
        }

        Guid secondId;
        using (IServiceScope scope2 = provider.CreateScope())
        {
            IRequestDispatcher dispatcher = scope2.ServiceProvider.GetRequiredService<IRequestDispatcher>();
            secondId = await dispatcher.SendAsync(new ScopedProbeRequest(), TestContext.Current.CancellationToken);
            secondId.ShouldBe(scope2.ServiceProvider.GetRequiredService<ScopedCorrelationToken>().Id);
        }

        firstId.ShouldNotBe(secondId);
    }

    [Theory]
    [InlineData(typeof(EchoOnlyBehavior))]
    [InlineData(typeof(IPipelineBehavior<,>))]
    [InlineData(typeof(SwappedTypeArgsBehavior<,>))]
    [InlineData(typeof(NonBehaviorOpenGeneric<,>))]
    public void AddOpenBehavior_InvalidType_ThrowsArgumentException(Type invalidType)
    {
        var services = new ServiceCollection();
        var builder = new RequestPipelineBuilder(services);

        _ = Should.Throw<ArgumentException>(() => builder.AddOpenBehavior(invalidType));
    }

    [Fact]
    public void AddRequestHandler_DoesNotOverrideExistingRegistration()
    {
        var customHandler = new CustomEchoRequestHandler();
        var services = new ServiceCollection();
        _ = services.AddSingleton<IRequestHandler<EchoRequest, EchoResponse>>(customHandler);
        _ = services.AddEventStoreRequestPipeline(pipeline =>
            pipeline.AddRequestHandler<EchoRequest, EchoResponse, EchoRequestHandler>());

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IRequestHandler<EchoRequest, EchoResponse>>().ShouldBeSameAs(customHandler);
    }

    private sealed record EchoRequest(string Value) : IRequest<EchoResponse>;

    private sealed record EchoResponse(string Value);

    private sealed record SecondaryRequest(int Number) : IRequest<SecondaryResponse>;

    private sealed record SecondaryResponse(int Number);

    private sealed record TokenProbeRequest : IRequest<string>;

    private sealed record ScopedProbeRequest : IRequest<Guid>;

    private sealed class ScopedCorrelationToken
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    private sealed class EchoRequestHandler(List<string> trace) : IRequestHandler<EchoRequest, EchoResponse>
    {
        public Task<EchoResponse> Handle(EchoRequest request, CancellationToken cancellationToken)
        {
            trace.Add($"handler:{request.Value}");
            return Task.FromResult(new EchoResponse($"handled:{request.Value}"));
        }
    }

    private sealed class CustomEchoRequestHandler : IRequestHandler<EchoRequest, EchoResponse>
    {
        public Task<EchoResponse> Handle(EchoRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new EchoResponse($"custom:{request.Value}"));
    }

    private sealed class SecondaryRequestHandler(List<string> trace) : IRequestHandler<SecondaryRequest, SecondaryResponse>
    {
        public Task<SecondaryResponse> Handle(SecondaryRequest request, CancellationToken cancellationToken)
        {
            trace.Add($"secondary-handler:{request.Number}");
            return Task.FromResult(new SecondaryResponse(request.Number * 2));
        }
    }

    private sealed class TokenProbeHandler(Action<CancellationToken> onToken) : IRequestHandler<TokenProbeRequest, string>
    {
        public Task<string> Handle(TokenProbeRequest request, CancellationToken cancellationToken)
        {
            onToken(cancellationToken);
            return Task.FromResult("ok");
        }
    }

    private sealed class ScopedProbeHandler(ScopedCorrelationToken token) : IRequestHandler<ScopedProbeRequest, Guid>
    {
        public Task<Guid> Handle(ScopedProbeRequest request, CancellationToken cancellationToken)
            => Task.FromResult(token.Id);
    }

    private sealed class OuterTrackingBehavior<TRequest, TResponse>(List<string> trace)
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            trace.Add("outer:enter");
            TResponse response = await next(cancellationToken).ConfigureAwait(false);
            trace.Add("outer:exit");
            return response;
        }
    }

    private sealed class InnerTrackingBehavior<TRequest, TResponse>(List<string> trace)
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            trace.Add("inner:enter");
            TResponse response = await next(cancellationToken).ConfigureAwait(false);
            trace.Add("inner:exit");
            return response;
        }
    }

    private sealed class EchoOnlyBehavior(List<string> trace) : IPipelineBehavior<EchoRequest, EchoResponse>
    {
        public async Task<EchoResponse> Handle(EchoRequest request, RequestHandlerDelegate<EchoResponse> next, CancellationToken cancellationToken)
        {
            trace.Add("echo-only:enter");
            EchoResponse response = await next(cancellationToken).ConfigureAwait(false);
            trace.Add("echo-only:exit");
            return response;
        }
    }

    private sealed class ShortCircuitBehavior<TRequest, TResponse>(List<string> trace)
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            trace.Add("short-circuit");
            throw new InvalidOperationException("short-circuited");
        }
    }

    private sealed class LinkedTokenBehavior<TRequest, TResponse>
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            return await next(linked.Token).ConfigureAwait(false);
        }
    }

    private sealed class DefaultNextBehavior<TRequest, TResponse>
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
            => next();
    }

    private sealed class SwappedTypeArgsBehavior<TResponse, TRequest>
        : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
            => next(cancellationToken);
    }

    private sealed class NonBehaviorOpenGeneric<TRequest, TResponse>;
}
