using System.Text;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Projections;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Projections;

public sealed class SharedProjectionSourceCaptureOptionsTests
{
    private readonly SharedProjectionSourceCaptureOptionsValidator _validator = new();

    [Fact]
    public void ValidateThrowsWhenOptionsIsNull()
    {
        _ = Should.Throw<ArgumentNullException>(() => _validator.Validate(null, null!));
    }

    [Fact]
    public void ValidateSucceedsForDefaultEmptyEnabledDomains()
    {
        var options = new SharedProjectionSourceCaptureOptions();

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.ShouldBeTrue();
        options.RequiresRegistration("orders").ShouldBeFalse();
    }

    [Fact]
    public void ValidateSucceedsForCanonicalLowercaseDomainsAndMatchesRequiresRegistration()
    {
        string maxLengthDomain = "a" + new string('b', 62) + "9";
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = ["a", "0", "orders", "counter-1", maxLengthDomain],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.ShouldBeTrue();
        foreach (string domain in options.EnabledDomains)
        {
            var identity = new AggregateIdentity("tenant-a", domain, "agg-1");
            options.RequiresRegistration(identity.Domain).ShouldBeTrue();
        }

        options.RequiresRegistration("other-domain").ShouldBeFalse();
    }

    [Fact]
    public void ValidateFailsWhenEnabledDomainsCollectionIsNull()
    {
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = null!,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain(nameof(SharedProjectionSourceCaptureOptions.EnabledDomains));
        result.FailureMessage.ShouldContain("must not be null");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("\r\n")]
    public void ValidateFailsForNullOrWhitespaceDomainEntry(string? domain)
    {
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = [domain!],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("EnabledDomains[0]");
    }

    [Theory]
    [InlineData(" orders")]
    [InlineData("orders ")]
    [InlineData(" orders ")]
    [InlineData("orders\n")]
    [InlineData("\torders")]
    [InlineData("Orders")]
    [InlineData("ORDERS")]
    [InlineData("orderS")]
    [InlineData("Counter-1")]
    [InlineData("-orders")]
    [InlineData("orders-")]
    [InlineData("-")]
    [InlineData("orders_1")]
    [InlineData("orders.v1")]
    [InlineData("orders:1")]
    [InlineData("orders/1")]
    [InlineData("*")]
    [InlineData("ordérs")]
    [InlineData("ord\0ers")]
    public void ValidateFailsForNonCanonicalDomainEntry(string domain)
    {
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = [domain],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("EnabledDomains[0]");
        result.FailureMessage.ShouldContain("canonical lowercase domain name");
    }

    [Fact]
    public void ValidateFailsForDomainExceedingMaximumLength()
    {
        string tooLongDomain = new('a', 65);
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = [tooLongDomain],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("EnabledDomains[0]");
    }

    [Fact]
    public void ValidateFailsForDuplicateDomainEntry()
    {
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = ["orders", "counter-1", "orders"],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("EnabledDomains[2]");
        result.FailureMessage.ShouldContain("duplicate");
    }

    [Fact]
    public void ValidateReportsAllInvalidEntriesTogether()
    {
        var options = new SharedProjectionSourceCaptureOptions
        {
            EnabledDomains = ["", "Orders", "orders", "orders"],
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.Failures.ShouldNotBeNull();
        result.Failures.Count().ShouldBe(3);
    }

    [Fact]
    public async Task AddEventStoreServerAcceptsEmptyDefaultConfigurationAtStartupAsync()
    {
        using IHost host = BuildHost();
        CancellationToken token = TestContext.Current.CancellationToken;

        await host.StartAsync(token).ConfigureAwait(true);

        SharedProjectionSourceCaptureOptions options =
            host.Services.GetRequiredService<IOptions<SharedProjectionSourceCaptureOptions>>().Value;
        options.EnabledDomains.ShouldBeEmpty();

        await host.StopAsync(token).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{}}}""")]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":[]}}}""")]
    public async Task AddEventStoreServerAcceptsEmptyJsonConfigurationAtStartupAsync(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddJsonStream(stream);
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();
        CancellationToken token = TestContext.Current.CancellationToken;

        await host.StartAsync(token).ConfigureAwait(true);

        SharedProjectionSourceCaptureOptions options =
            host.Services.GetRequiredService<IOptions<SharedProjectionSourceCaptureOptions>>().Value;
        options.EnabledDomains.ShouldBeEmpty();

        await host.StopAsync(token).ConfigureAwait(true);
    }

    [Fact]
    public async Task AddEventStoreServerAcceptsCanonicalDomainsAtStartupAsync()
    {
        using IHost host = BuildHost(new Dictionary<string, string?>
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:0"] = "orders",
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:1"] = "counter-1",
        });
        CancellationToken token = TestContext.Current.CancellationToken;

        await host.StartAsync(token).ConfigureAwait(true);

        SharedProjectionSourceCaptureOptions options =
            host.Services.GetRequiredService<IOptions<SharedProjectionSourceCaptureOptions>>().Value;
        options.EnabledDomains.ShouldBe(["orders", "counter-1"]);
        options.RequiresRegistration("orders").ShouldBeTrue();
        options.RequiresRegistration("counter-1").ShouldBeTrue();
        options.RequiresRegistration("Orders").ShouldBeFalse();

        await host.StopAsync(token).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" orders")]
    [InlineData("orders ")]
    [InlineData(" orders ")]
    [InlineData("Orders")]
    [InlineData("ORDERS")]
    [InlineData("orders_1")]
    [InlineData("-orders")]
    [InlineData("orders-")]
    public async Task AddEventStoreServerRejectsInvalidConfiguredDomainAtHostStartAndStartupValidatorAsync(string invalidDomain)
    {
        Dictionary<string, string?> settings = new()
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:0"] = invalidDomain,
        };

        using IHost host = BuildHost(settings);
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException startupValidatorException = await Should.ThrowAsync<OptionsValidationException>(
            () => host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(token)).ConfigureAwait(true);
        startupValidatorException.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));

        OptionsValidationException hostStartException = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);
        hostStartException.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsDuplicateConfiguredDomainsAtHostStartAsync()
    {
        using IHost host = BuildHost(new Dictionary<string, string?>
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:0"] = "orders",
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:1"] = "orders",
        });
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("duplicate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsNullEnabledDomainsConfiguredProgrammaticallyAtHostStartAsync()
    {
        using IHost host = BuildHost(configureServices: static services =>
            _ = services.Configure<SharedProjectionSourceCaptureOptions>(static options => options.EnabledDomains = null!));
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("must not be null", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":"orders"}}}""")]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":" "}}}""")]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":[null]}}}""")]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":[{"domain":"orders"}]}}}""")]
    [InlineData("""{"EventStore":{"SharedProjectionSourceCapture":{"EnabledDomains":["Orders"]}}}""")]
    public async Task AddEventStoreServerRejectsInvalidJsonConfigurationAtHostStartAsync(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddJsonStream(stream);
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsScalarEnabledDomainsConfigurationAtHostStartAsync()
    {
        using IHost host = BuildHost(new Dictionary<string, string?>
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains"] = "orders",
        });
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsNullEnabledDomainsElementAtHostStartAsync()
    {
        using IHost host = BuildHost(new Dictionary<string, string?>
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomains:0"] = null,
        });
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsUnknownKeyInCaptureSectionAtHostStartAsync()
    {
        using IHost host = BuildHost(new Dictionary<string, string?>
        {
            ["EventStore:SharedProjectionSourceCapture:EnabledDomain:0"] = "orders",
        });
        CancellationToken token = TestContext.Current.CancellationToken;

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync(token)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
    }

    [Fact]
    public async Task AddEventStoreServerRetainsBuiltInValidatorAlongsideConsumerValidatorAsync()
    {
        IValidateOptions<SharedProjectionSourceCaptureOptions> consumerValidator =
            Substitute.For<IValidateOptions<SharedProjectionSourceCaptureOptions>>();
        _ = consumerValidator.Validate(Arg.Any<string?>(), Arg.Any<SharedProjectionSourceCaptureOptions>())
            .Returns(ValidateOptionsResult.Success);

        using IHost host = BuildHost(
            new Dictionary<string, string?>
            {
                ["EventStore:SharedProjectionSourceCapture:EnabledDomains:0"] = "Orders",
            },
            services => _ = services.AddSingleton(consumerValidator));

        host.Services.GetServices<IValidateOptions<SharedProjectionSourceCaptureOptions>>()
            .ShouldContain(validator => validator is SharedProjectionSourceCaptureOptionsValidator);

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.Services.GetRequiredService<IAsyncStartupValidator>()
                .ValidateAsync(TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(SharedProjectionSourceCaptureOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("canonical lowercase domain name", StringComparison.Ordinal));
    }

    private static IHost BuildHost(
        IEnumerable<KeyValuePair<string, string?>>? settings = null,
        Action<IServiceCollection>? configureServices = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        if (settings is not null)
        {
            _ = builder.Configuration.AddInMemoryCollection(settings);
        }

        configureServices?.Invoke(builder.Services);
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        return builder.Build();
    }
}
