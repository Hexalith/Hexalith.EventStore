using System.Net;
using System.Net.Http.Headers;
using System.Text;

using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Http;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

public sealed class CatalogTransportIsolationTests
{
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, false, true)]
    public async Task OrdinaryRedirectConfigurationIsPreservedWhileDeclaredInvocationCannotRedirect(bool clientHandler, bool redirects, bool failingOwnerFactory, bool ownerNativeDefaults)
    {
        var fixture = new RouteCatalogTestFixture(); await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(r => r.Method == "query");
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build(); int ordinaryEffects = 0, declaredEffects = 0, foreignEffects = 0;
        string invocation = $"/v1.0/invoke/{target.AppId}/method/{target.Method}";
        sink.MapPost("/ordinary", () => Results.Redirect("/ordinary-complete", preserveMethod: true));
        sink.MapPost("/ordinary-complete", () => { ordinaryEffects++; return Results.NoContent(); });
        sink.MapPost(invocation, (HttpContext context) =>
        {
            context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString().ShouldBe(fixture.Candidate().RootDigest);
            declaredEffects++;
            return context.Request.Query.ContainsKey("redirect")
                ? Results.Redirect("/v1.0/invoke/foreign/method/unknown", preserveMethod: true) : Results.NoContent();
        });
        sink.MapPost("/v1.0/invoke/foreign/method/unknown", () => { foreignEffects++; return Results.NoContent(); });
        await sink.StartAsync();
        HttpMessageHandler primary = clientHandler ? new HttpClientHandler { AllowAutoRedirect = redirects }
            : new SocketsHttpHandler { AllowAutoRedirect = redirects };
        var services = new ServiceCollection(); services.AddSingleton<IRouteCatalogAuthority>(fixture.Authorities[0]);
        services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        if (failingOwnerFactory) services.Configure<RouteCatalogHostOptions>(options => options.InvocationTransportFactory = _ => throw new InvalidOperationException("owner factory failed locally"));
        if (ownerNativeDefaults) services.Configure<RouteCatalogHostOptions>(options => options.InvocationTransportFactory = _ => new SocketsHttpHandler());
        services.AddHttpClient("isolation", c => c.BaseAddress = new Uri(sink.Urls.Single())).ConfigurePrimaryHttpMessageHandler(() => primary);
        using var provider = services.BuildServiceProvider(); using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");
        using var ordinary = new HttpRequestMessage(HttpMethod.Post, "/ordinary");
        ordinary.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String("ordinary-user:password"u8));
        using var ordinaryResponse = await client.SendAsync(ordinary);
        ordinaryResponse.StatusCode.ShouldBe(redirects ? HttpStatusCode.NoContent : HttpStatusCode.TemporaryRedirect);
        ordinaryEffects.ShouldBe(redirects ? 1 : 0);
        if (failingOwnerFactory) await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.PostAsync(invocation, null));
        else
        {
            using var declared = await client.PostAsync(invocation, null); declared.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            using var redirected = await client.PostAsync(invocation + "?redirect=true", null); redirected.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
        }
        declaredEffects.ShouldBe(failingOwnerFactory ? 0 : 2); foreignEffects.ShouldBe(0);
        (primary is HttpClientHandler handler ? handler.AllowAutoRedirect : ((SocketsHttpHandler)primary).AllowAutoRedirect).ShouldBe(redirects);
        (await fixture.Store.ReadAsync(default)).State.Leases.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("empty", "dapr-app-id")]
    [InlineData("active", "dapr-app-id")]
    [InlineData("pending", "dapr-app-id")]
    [InlineData("empty", "DAPR-APP-ID")]
    [InlineData("active", "Dapr-App-Id")]
    [InlineData("pending", "DaPr-ApP-iD")]
    public async Task BasicDaprInvocationIsRefusedBeforeAuthorityOrHttpAcrossLifecyclePhases(string phase, string username)
    {
        var fixture = new RouteCatalogTestFixture(); var first = fixture.Candidate();
        if (phase != "empty") await fixture.ActivateAsync(first);
        if (phase == "pending") await fixture.Authorities[0].PrepareAsync(fixture.Candidate(2, first.RootDigest));
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(c => fixture.Authorities[0].AcquireAsync(c.Arg<CancellationToken>()));
        int effects = 0;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build(); sink.MapPost("/unknown", () => { effects++; return Results.NoContent(); }); await sink.StartAsync();
        using var client = new HttpClient(new RouteCatalogInvocationHandler(authority, new SocketsHttpHandler()));
        using var request = new HttpRequestMessage(HttpMethod.Post, sink.Urls.Single() + "/unknown");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(username + ":unknown-target")));
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.RootHeader, "caller-root");
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.EpochHeader, "999");
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(request));
        effects.ShouldBe(0); authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ClientCertificateOption.Manual)]
    [InlineData(ClientCertificateOption.Automatic)]
    public void NativeCertificateCredentialProxyAndConnectionSettingsSurviveIsolation(ClientCertificateOption mode)
    {
        var proxy = new WebProxy("http://127.0.0.1:54321"); var credentials = new NetworkCredential("<username>", "<password>");
        using var ordinary = new HttpClientHandler
        {
            AllowAutoRedirect = true, ClientCertificateOptions = mode, Credentials = credentials,
            DefaultProxyCredentials = credentials, Proxy = proxy, UseProxy = true,
            CheckCertificateRevocationList = true, MaxConnectionsPerServer = 7, MaxResponseHeadersLength = 23,
            ServerCertificateCustomValidationCallback = (_, _, _, _) => false,
        };
        using var guarded = RouteCatalogInvocationTransport.Create(ordinary);
        var copy = guarded.ShouldBeOfType<HttpClientHandler>();
        copy.AllowAutoRedirect.ShouldBeFalse(); ordinary.AllowAutoRedirect.ShouldBeTrue();
        copy.ClientCertificateOptions.ShouldBe(mode); copy.Credentials.ShouldBeSameAs(credentials);
        copy.DefaultProxyCredentials.ShouldBeSameAs(credentials); copy.Proxy.ShouldBeSameAs(proxy);
        copy.MaxConnectionsPerServer.ShouldBe(7); copy.MaxResponseHeadersLength.ShouldBe(23);
        copy.CheckCertificateRevocationList.ShouldBeTrue();
        copy.ServerCertificateCustomValidationCallback.ShouldBeSameAs(ordinary.ServerCertificateCustomValidationCallback);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CustomTransportNeedsExplicitSeparateOwnerConfigurationOnlyForInvocation(bool configured)
    {
        var fixture = new RouteCatalogTestFixture(); await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(r => r.Method == "query"); int ordinary = 0, invocation = 0;
        var options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = configured ? _ => new MockHttpMessageHandler(_ => { invocation++; return new(HttpStatusCode.NoContent); }) : null,
        });
        using var client = new HttpClient(new RouteCatalogInvocationHandler(fixture.Authorities[0],
            new MockHttpMessageHandler(_ => { ordinary++; return new(HttpStatusCode.Accepted); }), options));
        using var ordinaryResponse = await client.GetAsync("http://fixture/ordinary"); ordinaryResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string address = $"http://fixture/v1.0/invoke/{target.AppId}/method/{target.Method}";
        if (configured) { using var response = await client.PostAsync(address, null); response.StatusCode.ShouldBe(HttpStatusCode.NoContent); }
        else await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.PostAsync(address, null));
        ordinary.ShouldBe(1); invocation.ShouldBe(configured ? 1 : 0);
    }

    [Theory]
    [InlineData("undeclared", false)]
    [InlineData("undeclared", true)]
    [InlineData("actor", false)]
    [InlineData("declared", false)]
    [InlineData("declared-then-foreign", false)]
    [InlineData("chain-undeclared", false)]
    [InlineData("empty", false)]
    [InlineData("pending", false)]
    [InlineData("disabled", false)]
    public async Task OrdinaryRedirectFencesLaterDaprHops(string scenario, bool clientHandler)
    {
        var fixture = new RouteCatalogTestFixture();
        if (scenario is not "empty") await fixture.ActivateAsync(fixture.Candidate());
        if (scenario == "pending") await fixture.Authorities[0].PrepareAsync(fixture.Candidate(2, fixture.Candidate().RootDigest));
        var target = fixture.Envelope.Routes.First(r => r.Method == "query");
        string declaredPath = $"/v1.0/invoke/{target.AppId}/method/{target.Method}";
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(c => fixture.Authorities[0].AcquireAsync(c.Arg<CancellationToken>()));
        int undeclared = 0, actors = 0, declared = 0, foreign = 0, middle = 0;
        string? forwardedRoot = null;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapPost("/ordinary-undeclared", () => Results.Redirect("/v1.0/invoke/undeclared/method/unknown", preserveMethod: true));
        sink.MapPost("/ordinary-actor", () => Results.Redirect("/v1.0/actors/UndeclaredActor/id/method/Unknown", preserveMethod: true));
        sink.MapPost("/ordinary-declared", () => Results.Redirect(declaredPath, preserveMethod: true));
        sink.MapPost("/ordinary-foreign", () => Results.Redirect(declaredPath + "?redirect=true", preserveMethod: true));
        sink.MapPost("/ordinary-chain", () => Results.Redirect("/ordinary-middle", preserveMethod: true));
        sink.MapPost("/ordinary-middle", () => { middle++; return Results.Redirect("/v1.0/invoke/undeclared/method/unknown", preserveMethod: true); });
        sink.MapPost("/v1.0/invoke/undeclared/method/unknown", (HttpContext context) =>
        {
            forwardedRoot = context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString();
            undeclared++; return Results.NoContent();
        });
        sink.MapPost("/v1.0/actors/UndeclaredActor/id/method/Unknown", () => { actors++; return Results.NoContent(); });
        sink.MapPost("/v1.0/invoke/foreign/method/unknown", () => { foreign++; return Results.NoContent(); });
        sink.MapPost(declaredPath, (HttpContext context) =>
        {
            context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString().ShouldBe(fixture.Candidate().RootDigest);
            context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString().ShouldNotBe("caller-root");
            declared++;
            return context.Request.Query.ContainsKey("redirect")
                ? Results.Redirect("/v1.0/invoke/foreign/method/unknown", preserveMethod: true) : Results.NoContent();
        });
        await sink.StartAsync();
        bool redirects = scenario != "disabled";
        HttpMessageHandler primary = clientHandler ? new HttpClientHandler { AllowAutoRedirect = redirects }
            : new SocketsHttpHandler { AllowAutoRedirect = redirects };
        var services = new ServiceCollection(); services.AddSingleton<IRouteCatalogAuthority>(authority); services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        services.AddHttpClient("isolation", client => client.BaseAddress = new Uri(sink.Urls.Single())).ConfigurePrimaryHttpMessageHandler(() => primary);
        using var provider = services.BuildServiceProvider(); using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");
        string path = scenario switch
        {
            "actor" => "/ordinary-actor",
            "declared" => "/ordinary-declared",
            "declared-then-foreign" => "/ordinary-foreign",
            "chain-undeclared" => "/ordinary-chain",
            _ => "/ordinary-undeclared",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.RootHeader, "caller-root");
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.EpochHeader, "999");
        if (scenario is "declared" or "declared-then-foreign")
        {
            using var response = await client.SendAsync(request);
            response.StatusCode.ShouldBe(scenario == "declared" ? HttpStatusCode.NoContent : HttpStatusCode.TemporaryRedirect);
        }
        else if (scenario == "disabled")
        {
            using var response = await client.SendAsync(request);
            response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
        }
        else
        {
            var exception = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(request));
            exception.Message.ShouldContain(scenario == "actor"
                ? "Raw actor invocation"
                : scenario is "empty" or "pending"
                    ? "No complete catalog generation is serving."
                    : "outside the committed catalog");
        }
        undeclared.ShouldBe(0); actors.ShouldBe(0); foreign.ShouldBe(0); forwardedRoot.ShouldBeNull();
        declared.ShouldBe(scenario is "declared" or "declared-then-foreign" ? 1 : 0);
        middle.ShouldBe(scenario == "chain-undeclared" ? 1 : 0);
        authority.ReceivedCalls().Count().ShouldBe(scenario is "disabled" or "actor" ? 0 : 1);
        (primary is HttpClientHandler handler ? handler.AllowAutoRedirect : ((SocketsHttpHandler)primary).AllowAutoRedirect).ShouldBe(redirects);
        (await fixture.Store.ReadAsync(default)).State.Leases.ShouldBeEmpty();
    }

    [Fact]
    public async Task OrdinaryAutomaticRedirectPreservesNativeMethodAndBodyRules()
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        string? landedMethod = null, landedBody = null;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapPost("/found", () => Results.Redirect("/landed-get"));
        sink.MapGet("/landed-get", (HttpContext context) => { landedMethod = context.Request.Method; return Results.NoContent(); });
        sink.MapPost("/keep", () => Results.Redirect("/landed-body", preserveMethod: true));
        sink.MapPost("/landed-body", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            landedBody = await reader.ReadToEndAsync();
            landedMethod = context.Request.Method;
            return Results.NoContent();
        });
        await sink.StartAsync();
        var services = new ServiceCollection(); services.AddSingleton<IRouteCatalogAuthority>(authority); services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        services.AddHttpClient("isolation", client => client.BaseAddress = new Uri(sink.Urls.Single()))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = true });
        using var provider = services.BuildServiceProvider(); using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");
        using var found = new HttpRequestMessage(HttpMethod.Post, "/found") { Content = new StringContent("drop-me") };
        using var foundResponse = await client.SendAsync(found);
        foundResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent); landedMethod.ShouldBe("GET");
        using var keep = new HttpRequestMessage(HttpMethod.Post, "/keep") { Content = new StringContent("replay-me") };
        using var keepResponse = await client.SendAsync(keep);
        keepResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent); landedMethod.ShouldBe("POST"); landedBody.ShouldBe("replay-me");
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("unlisted-invoke", false)]
    [InlineData("unlisted-invoke", true)]
    [InlineData("raw-actor", false)]
    [InlineData("same-instance-factory", false)]
    [InlineData("failing-factory", false)]
    [InlineData("post-construction-enable", false)]
    public async Task DerivedHttpClientHandlerWithAutoRedirectFailsClosedWithoutIsolatedTransport(string scenario, bool synchronous)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        int ordinaryHits = 0, unlistedHits = 0, actorHits = 0;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapGet("/ordinary-invoke", () => { ordinaryHits++; return Results.Redirect("/v1.0/invoke/unlisted/method/unknown"); });
        sink.MapGet("/ordinary-actor", () => { ordinaryHits++; return Results.Redirect("/v1.0/actors/UndeclaredActor/id/method/Unknown"); });
        sink.MapGet("/v1.0/invoke/unlisted/method/unknown", () => { unlistedHits++; return Results.Ok("bypassed"); });
        sink.MapGet("/v1.0/actors/UndeclaredActor/id/method/Unknown", () => { actorHits++; return Results.Ok("bypassed"); });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var primary = new DerivedRedirectHttpClientHandler
        {
            AllowAutoRedirect = scenario != "post-construction-enable",
        };
        RouteCatalogInvocationTransport.Create(primary).ShouldBeNull();
        IOptions<RouteCatalogHostOptions>? options = scenario switch
        {
            "same-instance-factory" => Options.Create(new RouteCatalogHostOptions { InvocationTransportFactory = _ => primary }),
            "failing-factory" => Options.Create(new RouteCatalogHostOptions
            {
                InvocationTransportFactory = _ => throw new InvalidOperationException("owner factory failed locally"),
            }),
            _ => null,
        };

        using (var client = new HttpClient(new RouteCatalogInvocationHandler(authority, primary, options))
        {
            BaseAddress = new Uri(sink.Urls.Single()),
        })
        {
            if (scenario == "post-construction-enable")
            {
                primary.AllowAutoRedirect = true;
            }

            string path = scenario == "raw-actor" ? "/ordinary-actor" : "/ordinary-invoke";
            RouteCatalogUnavailableException exception;
            if (synchronous)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, path);
                exception = Should.Throw<RouteCatalogUnavailableException>(() => client.Send(request, TestContext.Current.CancellationToken));
            }
            else
            {
                exception = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.GetAsync(path, TestContext.Current.CancellationToken));
            }

            exception.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
            primary.AllowAutoRedirect.ShouldBeTrue();
        }

        ordinaryHits.ShouldBe(0);
        unlistedHits.ShouldBe(0);
        actorHits.ShouldBe(0);
        primary.SendCalls.ShouldBe(0);
        primary.DisposeCalls.ShouldBe(1);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task DerivedHttpClientHandlerWithDisabledRedirectsKeepsOrdinaryHttpAndDoesNotFollowDaprRedirect()
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));
        int ordinaryHits = 0, redirectHits = 0, unlistedHits = 0;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapGet("/ordinary-ok", () => { ordinaryHits++; return Results.Ok("ok"); });
        sink.MapGet("/ordinary-redirect", () => { redirectHits++; return Results.Redirect("/v1.0/invoke/unlisted/method/unknown"); });
        sink.MapGet("/v1.0/invoke/unlisted/method/unknown", () => { unlistedHits++; return Results.Ok("bypassed"); });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var primary = new DerivedRedirectHttpClientHandler { AllowAutoRedirect = false };
        using (var client = new HttpClient(new RouteCatalogInvocationHandler(authority, primary))
        {
            BaseAddress = new Uri(sink.Urls.Single()),
        })
        {
            using var okResponse = await client.GetAsync("/ordinary-ok", TestContext.Current.CancellationToken);
            okResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var redirectResponse = await client.GetAsync("/ordinary-redirect", TestContext.Current.CancellationToken);
            redirectResponse.StatusCode.ShouldBe(HttpStatusCode.Redirect);
            RouteCatalogUnavailableException invocationException = await Should.ThrowAsync<RouteCatalogUnavailableException>(
                () => client.PostAsync($"/v1.0/invoke/{target.AppId}/method/{target.Method}", null, TestContext.Current.CancellationToken));
            invocationException.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
            primary.AllowAutoRedirect.ShouldBeFalse();
        }

        ordinaryHits.ShouldBe(1);
        redirectHits.ShouldBe(1);
        unlistedHits.ShouldBe(0);
        primary.SendCalls.ShouldBe(2);
        primary.DisposeCalls.ShouldBe(1);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("unlisted-invoke")]
    [InlineData("raw-actor")]
    [InlineData("declared-invoke")]
    [InlineData("declared-then-foreign")]
    public async Task DerivedHttpClientHandlerWithAutoRedirectAndOwnerFactoryObservesOrdinaryRedirectsAndFencesDaprHops(string scenario)
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        string declaredPath = $"/v1.0/invoke/{target.AppId}/method/{target.Method}";
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));
        int ordinaryComplete = 0, unlisted = 0, actors = 0, declared = 0, foreign = 0;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapPost("/ordinary", () => Results.Redirect("/ordinary-complete", preserveMethod: true));
        sink.MapPost("/ordinary-complete", () => { ordinaryComplete++; return Results.NoContent(); });
        sink.MapPost("/ordinary-unlisted", () => Results.Redirect("/v1.0/invoke/unlisted/method/unknown", preserveMethod: true));
        sink.MapPost("/ordinary-actor", () => Results.Redirect("/v1.0/actors/UndeclaredActor/id/method/Unknown", preserveMethod: true));
        sink.MapPost("/ordinary-declared", () => Results.Redirect(declaredPath, preserveMethod: true));
        sink.MapPost("/ordinary-foreign", () => Results.Redirect(declaredPath + "?redirect=true", preserveMethod: true));
        sink.MapPost("/v1.0/invoke/unlisted/method/unknown", () => { unlisted++; return Results.Ok("bypassed"); });
        sink.MapPost("/v1.0/actors/UndeclaredActor/id/method/Unknown", () => { actors++; return Results.Ok("bypassed"); });
        sink.MapPost("/v1.0/invoke/foreign/method/unknown", () => { foreign++; return Results.Ok("bypassed"); });
        sink.MapPost(declaredPath, (HttpContext context) =>
        {
            context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString().ShouldBe(fixture.Candidate().RootDigest);
            context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString().ShouldNotBe("caller-root");
            declared++;
            return context.Request.Query.ContainsKey("redirect")
                ? Results.Redirect("/v1.0/invoke/foreign/method/unknown", preserveMethod: true)
                : Results.NoContent();
        });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var primary = new DerivedRedirectHttpClientHandler { AllowAutoRedirect = true };
        var isolated = new DerivedRedirectHttpClientHandler { AllowAutoRedirect = true };
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => isolated,
        });

        using (var client = new HttpClient(new RouteCatalogInvocationHandler(authority, primary, options))
        {
            BaseAddress = new Uri(sink.Urls.Single()),
        })
        {
            string path = scenario switch
            {
                "ordinary" => "/ordinary",
                "raw-actor" => "/ordinary-actor",
                "declared-invoke" => "/ordinary-declared",
                "declared-then-foreign" => "/ordinary-foreign",
                _ => "/ordinary-unlisted",
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.RootHeader, "caller-root");
            request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.EpochHeader, "999");

            if (scenario == "ordinary")
            {
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
            else if (scenario is "declared-invoke" or "declared-then-foreign")
            {
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                response.StatusCode.ShouldBe(scenario == "declared-invoke" ? HttpStatusCode.NoContent : HttpStatusCode.TemporaryRedirect);
            }
            else
            {
                var exception = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(request, TestContext.Current.CancellationToken));
                exception.Message.ShouldContain(scenario == "raw-actor" ? "Raw actor invocation" : "outside the committed catalog");
            }

            primary.AllowAutoRedirect.ShouldBeTrue();
            isolated.AllowAutoRedirect.ShouldBeFalse();
        }

        ordinaryComplete.ShouldBe(scenario == "ordinary" ? 1 : 0);
        unlisted.ShouldBe(0);
        actors.ShouldBe(0);
        foreign.ShouldBe(0);
        declared.ShouldBe(scenario is "declared-invoke" or "declared-then-foreign" ? 1 : 0);
        primary.SendCalls.ShouldBe(0);
        isolated.SendCalls.ShouldBeGreaterThan(0);
        primary.DisposeCalls.ShouldBe(1);
        isolated.DisposeCalls.ShouldBe(1);
        authority.ReceivedCalls().Count().ShouldBe(scenario is "ordinary" or "raw-actor" ? 0 : 1);
        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RedirectingDelegatingHandlerWrapperFailsClosedWithoutRedirectDisabledFactory(bool factoryReturnsRedirectingWrapper)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        int ordinaryHits = 0, unlistedHits = 0;
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapGet("/ordinary", () => { ordinaryHits++; return Results.Redirect("/v1.0/invoke/unlisted/method/unknown"); });
        sink.MapGet("/v1.0/invoke/unlisted/method/unknown", () => { unlistedHits++; return Results.Ok("bypassed"); });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var primaryInner = new DerivedRedirectHttpClientHandler { AllowAutoRedirect = true };
        var primary = new RedirectWrappingDelegatingHandler(primaryInner);
        DerivedRedirectHttpClientHandler? factoryInner = factoryReturnsRedirectingWrapper
            ? new DerivedRedirectHttpClientHandler { AllowAutoRedirect = true }
            : null;
        IOptions<RouteCatalogHostOptions>? options = factoryReturnsRedirectingWrapper
            ? Options.Create(new RouteCatalogHostOptions
            {
                InvocationTransportFactory = _ => new RedirectWrappingDelegatingHandler(factoryInner!),
            })
            : null;

        using (var client = new HttpClient(new RouteCatalogInvocationHandler(authority, primary, options))
        {
            BaseAddress = new Uri(sink.Urls.Single()),
        })
        {
            RouteCatalogUnavailableException exception = await Should.ThrowAsync<RouteCatalogUnavailableException>(
                () => client.GetAsync("/ordinary", TestContext.Current.CancellationToken));
            exception.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
            primaryInner.AllowAutoRedirect.ShouldBeTrue();
        }

        ordinaryHits.ShouldBe(0);
        unlistedHits.ShouldBe(0);
        primaryInner.SendCalls.ShouldBe(0);
        primaryInner.DisposeCalls.ShouldBe(1);
        if (factoryInner is not null)
        {
            factoryInner.SendCalls.ShouldBe(0);
            factoryInner.DisposeCalls.ShouldBe(1);
        }

        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("POST", HttpStatusCode.SeeOther, HttpStatusCode.TemporaryRedirect)]
    [InlineData("POST", HttpStatusCode.Found, HttpStatusCode.PermanentRedirect)]
    [InlineData("POST", HttpStatusCode.Moved, HttpStatusCode.TemporaryRedirect)]
    [InlineData("PUT", HttpStatusCode.SeeOther, HttpStatusCode.TemporaryRedirect)]
    [InlineData("POST", HttpStatusCode.MultipleChoices, HttpStatusCode.PermanentRedirect)]
    public async Task ForceGetRedirectDiscardsReplayableContentAcrossLaterPreservingRedirects(
        string initialMethod,
        HttpStatusCode forceGetStatus,
        HttpStatusCode preservingStatus)
    {
        const string payload = "{\"secret\":\"drop-me\"}";
        const string customHeaderName = "X-Original-Payload";
        const string customHeaderValue = "orig-payload-tag";

        var authority = Substitute.For<IRouteCatalogAuthority>();
        string? hop1Method = null, hop1Body = null, hop1ContentType = null, hop1CustomHeader = null;
        string? hop2Method = null, hop2Body = null, hop2ContentType = null;
        bool hop2HasContentLength = true, hop2HasContentType = true, hop2HasCustomHeader = true, hop2HasTransferEncoding = true;
        string? finalMethod = null, finalBody = null, finalContentType = null;
        bool finalHasContentLength = true, finalHasContentType = true, finalHasCustomHeader = true, finalHasTransferEncoding = true;

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapMethods("/start", [initialMethod], async (HttpContext context) =>
        {
            hop1Method = context.Request.Method;
            using var reader = new StreamReader(context.Request.Body);
            hop1Body = await reader.ReadToEndAsync(context.RequestAborted);
            hop1ContentType = context.Request.ContentType;
            hop1CustomHeader = context.Request.Headers[customHeaderName].ToString();
            context.Response.StatusCode = (int)forceGetStatus;
            context.Response.Headers.Location = "/hop-two";
            return Results.Empty;
        });
        sink.MapGet("/hop-two", async (HttpContext context) =>
        {
            hop2Method = context.Request.Method;
            using var reader = new StreamReader(context.Request.Body);
            hop2Body = await reader.ReadToEndAsync(context.RequestAborted);
            hop2ContentType = context.Request.ContentType;
            hop2HasContentLength = context.Request.Headers.ContainsKey("Content-Length") || context.Request.ContentLength is not null;
            hop2HasContentType = context.Request.Headers.ContainsKey("Content-Type");
            hop2HasCustomHeader = context.Request.Headers.ContainsKey(customHeaderName);
            hop2HasTransferEncoding = context.Request.Headers.ContainsKey("Transfer-Encoding");
            context.Response.StatusCode = (int)preservingStatus;
            context.Response.Headers.Location = "/final";
            return Results.Empty;
        });
        sink.MapGet("/final", async (HttpContext context) =>
        {
            finalMethod = context.Request.Method;
            using var reader = new StreamReader(context.Request.Body);
            finalBody = await reader.ReadToEndAsync(context.RequestAborted);
            finalContentType = context.Request.ContentType;
            finalHasContentLength = context.Request.Headers.ContainsKey("Content-Length") || context.Request.ContentLength is not null;
            finalHasContentType = context.Request.Headers.ContainsKey("Content-Type");
            finalHasCustomHeader = context.Request.Headers.ContainsKey(customHeaderName);
            finalHasTransferEncoding = context.Request.Headers.ContainsKey("Transfer-Encoding");
            return Results.NoContent();
        });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddSingleton<IRouteCatalogAuthority>(authority);
        services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        services.AddHttpClient("isolation", client => client.BaseAddress = new Uri(sink.Urls.Single()))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = true });
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        content.Headers.TryAddWithoutValidation(customHeaderName, customHeaderValue);
        using var request = new HttpRequestMessage(new HttpMethod(initialMethod), "/start") { Content = content };
        request.Headers.TransferEncodingChunked = true;

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        hop1Method.ShouldBe(initialMethod);
        hop1Body.ShouldBe(payload);
        hop1ContentType.ShouldBe("application/json; charset=utf-8");
        hop1CustomHeader.ShouldBe(customHeaderValue);

        hop2Method.ShouldBe("GET");
        hop2Body.ShouldBeEmpty();
        hop2ContentType.ShouldBeNull();
        hop2HasContentLength.ShouldBeFalse();
        hop2HasContentType.ShouldBeFalse();
        hop2HasCustomHeader.ShouldBeFalse();
        hop2HasTransferEncoding.ShouldBeFalse();

        finalMethod.ShouldBe("GET");
        finalBody.ShouldBeEmpty();
        finalContentType.ShouldBeNull();
        finalHasContentLength.ShouldBeFalse();
        finalHasContentType.ShouldBeFalse();
        finalHasCustomHeader.ShouldBeFalse();
        finalHasTransferEncoding.ShouldBeFalse();
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ConsecutiveMethodPreservingRedirectsPreserveBodyAndContentHeadersUntilForceGet()
    {
        const string payload = "{\"keep\":\"across-307-and-308\"}";
        const string customHeaderName = "X-Payload-Tag";
        const string customHeaderValue = "preserve-me";
        long expectedLength = Encoding.UTF8.GetByteCount(payload);

        var authority = Substitute.For<IRouteCatalogAuthority>();
        var observedPosts = new List<(string Path, string Method, string Body, string? ContentType, long? ContentLength, string CustomHeader)>();
        string? afterDropMethod = null, afterDropBody = null, afterDropContentType = null;
        bool afterDropHasContentLength = true, afterDropHasCustomHeader = true;

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapPost("/preserve-start", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            observedPosts.Add((
                context.Request.Path.Value!,
                context.Request.Method,
                await reader.ReadToEndAsync(context.RequestAborted),
                context.Request.ContentType,
                context.Request.ContentLength,
                context.Request.Headers[customHeaderName].ToString()));
            context.Response.StatusCode = (int)HttpStatusCode.TemporaryRedirect;
            context.Response.Headers.Location = "/preserve-hop-two";
            return Results.Empty;
        });
        sink.MapPost("/preserve-hop-two", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            observedPosts.Add((
                context.Request.Path.Value!,
                context.Request.Method,
                await reader.ReadToEndAsync(context.RequestAborted),
                context.Request.ContentType,
                context.Request.ContentLength,
                context.Request.Headers[customHeaderName].ToString()));
            context.Response.StatusCode = (int)HttpStatusCode.PermanentRedirect;
            context.Response.Headers.Location = "/preserve-final";
            return Results.Empty;
        });
        sink.MapPost("/preserve-final", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            observedPosts.Add((
                context.Request.Path.Value!,
                context.Request.Method,
                await reader.ReadToEndAsync(context.RequestAborted),
                context.Request.ContentType,
                context.Request.ContentLength,
                context.Request.Headers[customHeaderName].ToString()));
            return Results.NoContent();
        });
        sink.MapPost("/mixed-start", () => Results.Redirect("/mixed-drop", preserveMethod: true));
        sink.MapPost("/mixed-drop", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            observedPosts.Add((
                context.Request.Path.Value!,
                context.Request.Method,
                await reader.ReadToEndAsync(context.RequestAborted),
                context.Request.ContentType,
                context.Request.ContentLength,
                context.Request.Headers[customHeaderName].ToString()));
            context.Response.StatusCode = (int)HttpStatusCode.SeeOther;
            context.Response.Headers.Location = "/mixed-get-hop";
            return Results.Empty;
        });
        sink.MapGet("/mixed-get-hop", (HttpContext context) =>
        {
            context.Response.StatusCode = (int)HttpStatusCode.TemporaryRedirect;
            context.Response.Headers.Location = "/mixed-final-get";
            return Results.Empty;
        });
        sink.MapGet("/mixed-final-get", async (HttpContext context) =>
        {
            afterDropMethod = context.Request.Method;
            using var reader = new StreamReader(context.Request.Body);
            afterDropBody = await reader.ReadToEndAsync(context.RequestAborted);
            afterDropContentType = context.Request.ContentType;
            afterDropHasContentLength = context.Request.Headers.ContainsKey("Content-Length") || context.Request.ContentLength is not null;
            afterDropHasCustomHeader = context.Request.Headers.ContainsKey(customHeaderName);
            return Results.NoContent();
        });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddSingleton<IRouteCatalogAuthority>(authority);
        services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        services.AddHttpClient("isolation", client => client.BaseAddress = new Uri(sink.Urls.Single()))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = true });
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");

        using (var content = new StringContent(payload, Encoding.UTF8, "application/json"))
        {
            content.Headers.TryAddWithoutValidation(customHeaderName, customHeaderValue);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/preserve-start") { Content = content };
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using (var mixedContent = new StringContent(payload, Encoding.UTF8, "application/json"))
        {
            mixedContent.Headers.TryAddWithoutValidation(customHeaderName, customHeaderValue);
            using var mixedRequest = new HttpRequestMessage(HttpMethod.Post, "/mixed-start") { Content = mixedContent };
            using var mixedResponse = await client.SendAsync(mixedRequest, TestContext.Current.CancellationToken);
            mixedResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        observedPosts.Count.ShouldBe(4);
        observedPosts.Select(entry => entry.Path).ShouldBe(["/preserve-start", "/preserve-hop-two", "/preserve-final", "/mixed-drop"]);
        foreach (var entry in observedPosts)
        {
            entry.Method.ShouldBe("POST");
            entry.Body.ShouldBe(payload);
            entry.ContentType.ShouldBe("application/json; charset=utf-8");
            entry.ContentLength.ShouldBe(expectedLength);
            entry.CustomHeader.ShouldBe(customHeaderValue);
        }

        afterDropMethod.ShouldBe("GET");
        afterDropBody.ShouldBeEmpty();
        afterDropContentType.ShouldBeNull();
        afterDropHasContentLength.ShouldBeFalse();
        afterDropHasCustomHeader.ShouldBeFalse();
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ForceGetFollowedByTemporaryRedirectToCatalogFencedRouteDoesNotRecreateBody()
    {
        const string payload = "{\"secret\":\"must-not-reappear-on-dapr-get\"}";
        const string customHeaderName = "X-Original-Payload";

        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        string declaredPath = $"/v1.0/invoke/{target.AppId}/method/{target.Method}";

        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));

        int declaredHits = 0;
        string? daprMethod = null, daprBody = null, daprContentType = null, daprRootHeader = null;
        bool daprHasContentLength = true, daprHasContentType = true, daprHasCustomHeader = true, daprHasTransferEncoding = true;

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var sink = builder.Build();
        sink.MapPost("/ordinary-start", (HttpContext context) =>
        {
            context.Response.StatusCode = (int)HttpStatusCode.SeeOther;
            context.Response.Headers.Location = "/ordinary-mid";
            return Results.Empty;
        });
        sink.MapGet("/ordinary-mid", (HttpContext context) =>
        {
            context.Response.StatusCode = (int)HttpStatusCode.TemporaryRedirect;
            context.Response.Headers.Location = declaredPath;
            return Results.Empty;
        });
        sink.MapGet(declaredPath, async (HttpContext context) =>
        {
            declaredHits++;
            daprMethod = context.Request.Method;
            daprRootHeader = context.Request.Headers[RouteCatalogInvocationHandler.RootHeader].ToString();
            using var reader = new StreamReader(context.Request.Body);
            daprBody = await reader.ReadToEndAsync(context.RequestAborted);
            daprContentType = context.Request.ContentType;
            daprHasContentLength = context.Request.Headers.ContainsKey("Content-Length") || context.Request.ContentLength is not null;
            daprHasContentType = context.Request.Headers.ContainsKey("Content-Type");
            daprHasCustomHeader = context.Request.Headers.ContainsKey(customHeaderName);
            daprHasTransferEncoding = context.Request.Headers.ContainsKey("Transfer-Encoding");
            return Results.NoContent();
        });
        await sink.StartAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddSingleton<IRouteCatalogAuthority>(authority);
        services.AddEventStoreRouteCatalog(new ConfigurationBuilder().Build());
        services.AddHttpClient("isolation", client => client.BaseAddress = new Uri(sink.Urls.Single()))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = true });
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("isolation");

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        content.Headers.TryAddWithoutValidation(customHeaderName, "leak-check");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/ordinary-start") { Content = content };
        request.Headers.TransferEncodingChunked = true;

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        declaredHits.ShouldBe(1);
        daprMethod.ShouldBe("GET");
        daprRootHeader.ShouldBe(fixture.Candidate().RootDigest);
        daprBody.ShouldBeEmpty();
        daprContentType.ShouldBeNull();
        daprHasContentLength.ShouldBeFalse();
        daprHasContentType.ShouldBeFalse();
        daprHasCustomHeader.ShouldBeFalse();
        daprHasTransferEncoding.ShouldBeFalse();
        authority.ReceivedCalls().Count().ShouldBe(1);
        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/process", false)]
    [InlineData("/process", true)]
    [InlineData("process", false)]
    [InlineData("process", true)]
    [InlineData("/query?tenant=a#frag", false)]
    [InlineData("query?tenant=a#frag", false)]
    [InlineData("", false)]
    [InlineData("?query=1", false)]
    [InlineData("/internal/routing/catalog-generation", false)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    public async Task RelativeOrNullUriWithDaprAppIdFailsClosedBeforeAuthorityOrTransport(string? relativePath, bool synchronous)
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));

        int ordinaryCalls = 0, invocationCalls = 0;
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            ControlPlaneAppIds = [target.AppId],
            InvocationTransportFactory = _ => new MockHttpMessageHandler(_ =>
            {
                invocationCalls++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }),
        });

        using var handler = new RouteCatalogInvocationHandler(
            authority,
            new MockHttpMessageHandler(_ =>
            {
                ordinaryCalls++;
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }),
            options);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, relativePath is null ? null : new Uri(relativePath, UriKind.Relative));
        request.Headers.TryAddWithoutValidation("dapr-app-id", target.AppId);
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.RootHeader, "forged-root");
        request.Headers.TryAddWithoutValidation(RouteCatalogInvocationHandler.EpochHeader, "999");

        RouteCatalogUnavailableException exception = synchronous
            ? Should.Throw<RouteCatalogUnavailableException>(() => invoker.Send(request, TestContext.Current.CancellationToken))
            : await Should.ThrowAsync<RouteCatalogUnavailableException>(() => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        exception.Category.ShouldBe(RouteCatalogRefusalReason.Disagreement);
        exception.Message.ShouldContain("absolute request URI");
        ordinaryCalls.ShouldBe(0);
        invocationCalls.ShouldBe(0);
        authority.ReceivedCalls().ShouldBeEmpty();
        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/v1.0/invoke/{app}/method/{method}", "absolute request URI", false)]
    [InlineData("/v1.0/invoke/{app}/method/{method}", "absolute request URI", true)]
    [InlineData("v1.0/invoke/{app}/method/{method}", "absolute request URI", false)]
    [InlineData("/v1.0/invoke/{app}/method/{method}?foo=bar#frag", "absolute request URI", false)]
    [InlineData("./v1.0/invoke/{app}/method/{method}", "absolute request URI", false)]
    [InlineData("//127.0.0.1:3500/v1.0/invoke/{app}/method/{method}", "absolute request URI", false)]
    [InlineData("/v1.0/actors/OrderActor/123/method/Run", "Raw actor invocation", false)]
    [InlineData("/v1.0/actors/OrderActor/123/method/Run", "Raw actor invocation", true)]
    [InlineData("v1.0/actors/OrderActor/123/method/Run", "Raw actor invocation", false)]
    [InlineData("/%761.0/actors/OrderActor/123/method/Run?k=v#frag", "Raw actor invocation", false)]
    [InlineData("../v1.0/actors/OrderActor/123/method/Run", "Raw actor invocation", false)]
    [InlineData("//[::1", "cannot be resolved safely", false)]
    public async Task RelativeDaprInvokeActorAndMalformedUrisFailClosedWithoutDaprAppIdHeader(
        string relativeTemplate,
        string expectedMessageFragment,
        bool synchronous)
    {
        ArgumentNullException.ThrowIfNull(relativeTemplate);
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        string relativeUriText = relativeTemplate
            .Replace("{app}", target.AppId, StringComparison.Ordinal)
            .Replace("{method}", target.Method, StringComparison.Ordinal);

        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));

        int ordinaryCalls = 0, invocationCalls = 0;
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => new MockHttpMessageHandler(_ =>
            {
                invocationCalls++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }),
        });

        using var handler = new RouteCatalogInvocationHandler(
            authority,
            new MockHttpMessageHandler(_ =>
            {
                ordinaryCalls++;
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }),
            options);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(relativeUriText, UriKind.Relative));

        RouteCatalogUnavailableException exception = synchronous
            ? Should.Throw<RouteCatalogUnavailableException>(() => invoker.Send(request, TestContext.Current.CancellationToken))
            : await Should.ThrowAsync<RouteCatalogUnavailableException>(() => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        exception.Category.ShouldBe(RouteCatalogRefusalReason.Disagreement);
        exception.Message.ShouldContain(expectedMessageFragment);
        ordinaryCalls.ShouldBe(0);
        invocationCalls.ShouldBe(0);
        authority.ReceivedCalls().ShouldBeEmpty();
        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/prefix/v1.0/invoke/app/method/query")]
    [InlineData("prefix/v1.0/invoke/app/method/query?foo=bar")]
    public async Task RelativeNestedInvokePathFailsClosedWhenTechnicalHttpBindingIsRequired(string relativeUriText)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        int ordinaryCalls = 0, invocationCalls = 0;
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            RequireTechnicalHttpBinding = true,
            InvocationTransportFactory = _ => new MockHttpMessageHandler(_ =>
            {
                invocationCalls++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }),
        });

        using var handler = new RouteCatalogInvocationHandler(
            authority,
            new MockHttpMessageHandler(_ =>
            {
                ordinaryCalls++;
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }),
            options);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(relativeUriText, UriKind.Relative));

        RouteCatalogUnavailableException exception = await Should.ThrowAsync<RouteCatalogUnavailableException>(
            () => invoker.SendAsync(request, TestContext.Current.CancellationToken));

        exception.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
        ordinaryCalls.ShouldBe(0);
        invocationCalls.ShouldBe(0);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/ordinary/health")]
    [InlineData("ordinary/health?probe=1#top")]
    [InlineData("")]
    [InlineData(null)]
    public async Task OrdinaryNonDaprRelativeAndNullUriRequestsReachOrdinaryTransportWithoutAbsolutePathError(string? relativePath)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        int ordinaryCalls = 0, invocationCalls = 0;
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => new MockHttpMessageHandler(_ =>
            {
                invocationCalls++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }),
        });

        using var handler = new RouteCatalogInvocationHandler(
            authority,
            new MockHttpMessageHandler(_ =>
            {
                ordinaryCalls++;
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }),
            options);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, relativePath is null ? null : new Uri(relativePath, UriKind.Relative));

        using HttpResponseMessage response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        ordinaryCalls.ShouldBe(1);
        invocationCalls.ShouldBe(0);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DelegatingHandlerRewritingRequestToRelativeDaprAppIdUriFailsClosedUnderHttpClient(bool synchronous)
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        var target = fixture.Envelope.Routes.First(route => route.Method == "query");
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(call => fixture.Authorities[0].AcquireAsync(call.Arg<CancellationToken>()));

        int ordinaryCalls = 0, invocationCalls = 0;
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => new MockHttpMessageHandler(_ =>
            {
                invocationCalls++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }),
        });

        using var primary = new RouteCatalogInvocationHandler(
            authority,
            new MockHttpMessageHandler(_ =>
            {
                ordinaryCalls++;
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }),
            options);
        using var rewriter = new RelativeUriRewritingDelegatingHandler(new Uri("/" + target.Method, UriKind.Relative), primary);
        using var client = new HttpClient(rewriter)
        {
            BaseAddress = new Uri("http://127.0.0.1:3500/"),
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/" + target.Method);
        request.Headers.TryAddWithoutValidation("dapr-app-id", target.AppId);

        RouteCatalogUnavailableException exception = synchronous
            ? Should.Throw<RouteCatalogUnavailableException>(() => client.Send(request, TestContext.Current.CancellationToken))
            : await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(request, TestContext.Current.CancellationToken));

        exception.Category.ShouldBe(RouteCatalogRefusalReason.Disagreement);
        exception.Message.ShouldContain("absolute request URI");
        ordinaryCalls.ShouldBe(0);
        invocationCalls.ShouldBe(0);
        authority.ReceivedCalls().ShouldBeEmpty();
        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }
}
