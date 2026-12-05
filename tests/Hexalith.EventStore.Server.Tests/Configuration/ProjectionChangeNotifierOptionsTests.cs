using System.Security.Cryptography;

using Dapr.Client;

using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Configuration;

public class ProjectionChangeNotifierOptionsTests {
    private readonly ValidateProjectionChangeNotifierOptions _validator = new();

    [Fact]
    public void DefaultValues_AreCorrect() {
        var options = new ProjectionChangeNotifierOptions();

        options.PubSubName.ShouldBe(ProjectionChangeNotifierOptions.DefaultPubSubName);
        options.Transport.ShouldBe(ProjectionChangeTransport.Direct);
        options.MaxDetailMetadataEntries.ShouldBe(ProjectionChangeNotifierOptions.DefaultMaxDetailMetadataEntries);
        options.MaxDetailMetadataBytes.ShouldBe(ProjectionChangeNotifierOptions.DefaultMaxDetailMetadataBytes);
    }

    [Fact]
    public void Validation_DefaultDirectTransport_Succeeds() {
        var options = new ProjectionChangeNotifierOptions();

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Validation_PubSubFailsRegardlessOfIssuerCapability(bool? issuerCanBind)
    {
        IWorkloadAssertionIssuer? issuer = issuerCanBind.HasValue ? Issuer(issuerCanBind.Value) : null;
        var validator = new ValidateProjectionChangeNotifierOptions(issuer);

        ValidateOptionsResult result = validator.Validate(null, new ProjectionChangeNotifierOptions {
            Transport = ProjectionChangeTransport.PubSub,
            PubSubName = string.Empty,
        });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Transport=Direct");
        result.FailureMessage.ShouldContain("remove the stale projection-changed subscription");
        if (issuer is not null)
        {
            issuer.ReceivedCalls().ShouldBeEmpty();
        }
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    public async Task AddEventStoreServer_PubSubIsRefusedAtStartup(bool authorityMode, bool enableAuthorityBindings, bool customIssuer)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal) {
            ["EventStore:ProjectionChanges:Transport"] = nameof(ProjectionChangeTransport.PubSub),
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
        };
        if (authorityMode)
        {
            settings["Authentication:JwtBearer:Authority"] = "https://identity.example.test/realms/hexalith";
            settings["Authentication:JwtBearer:SigningKey"] = null;
            settings["Authentication:JwtBearer:Issuer"] = "https://identity.example.test/realms/hexalith";
            settings["Authentication:JwtBearer:AllowedAlgorithms:0"] = "RS256";
            settings["Authentication:JwtBearer:RequireHttpsMetadata"] = "true";
            settings["Authentication:WorkloadIssuer:ClientId"] = "eventstore";
            settings["Authentication:WorkloadIssuer:ClientSecret"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            settings["Authentication:WorkloadIssuer:EnableResourceBindingRequests"] = enableAuthorityBindings.ToString();
        }
        else
        {
            settings["Authentication:JwtBearer:Authority"] = null;
            settings["Authentication:JwtBearer:Issuer"] = "hexalith-dev";
            settings["Authentication:JwtBearer:SigningKey"] = AuthenticationTestEnvironment.SigningKey;
            settings["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256";
            settings["Authentication:JwtBearer:RequireHttpsMetadata"] = "false";
        }

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings {
            ApplicationName = "Hexalith.EventStore",
            EnvironmentName = authorityMode ? Environments.Production : Environments.Development,
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddSingleton(Substitute.For<DaprClient>());
        if (customIssuer)
        {
            builder.Services.AddSingleton(Issuer(canBind: true));
        }
        builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        host.Services.GetRequiredService<IWorkloadAssertionIssuer>().CanBindResources.ShouldBe(!authorityMode || enableAuthorityBindings);
        OptionsValidationException failure = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync());
        failure.Message.ShouldContain("Transport=Direct");
        failure.Message.ShouldContain("remove the stale projection-changed subscription");
    }

    private static IWorkloadAssertionIssuer Issuer(bool canBind) {
        IWorkloadAssertionIssuer issuer = Substitute.For<IWorkloadAssertionIssuer>();
        _ = issuer.CanBindResources.Returns(canBind);
        return issuer;
    }

    [Theory]
    [InlineData(ProjectionChangeTransport.PubSub)]
    [InlineData(ProjectionChangeTransport.Direct)]
    public async Task AddEventStoreServer_ValidatesTransportAlongsideAnEarlierHostValidator(ProjectionChangeTransport transport)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = "Hexalith.EventStore",
            EnvironmentName = Environments.Development,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["EventStore:ProjectionChanges:Transport"] = transport.ToString(),
            ["Authentication:JwtBearer:Authority"] = null,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:Issuer"] = "hexalith-dev",
            ["Authentication:JwtBearer:SigningKey"] = AuthenticationTestEnvironment.SigningKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
        });

        IValidateOptions<ProjectionChangeNotifierOptions> hostValidator = Substitute.For<IValidateOptions<ProjectionChangeNotifierOptions>>();
        _ = hostValidator.Validate(Arg.Any<string?>(), Arg.Any<ProjectionChangeNotifierOptions>()).Returns(ValidateOptionsResult.Success);
        builder.Services.AddSingleton(hostValidator);
        builder.Services.AddSingleton(Substitute.For<DaprClient>());
        builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();
        CancellationToken token = TestContext.Current.CancellationToken;

        if (transport == ProjectionChangeTransport.PubSub)
        {
            OptionsValidationException failure = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync(token));
            failure.OptionsType.ShouldBe(typeof(ProjectionChangeNotifierOptions));
            failure.Message.ShouldContain("Transport=Direct");
            failure.Message.ShouldContain("remove the stale projection-changed subscription");
        }
        else
        {
            await host.StartAsync(token);
            await host.StopAsync(token);
        }

        _ = hostValidator.Received().Validate(Arg.Any<string?>(), Arg.Is<ProjectionChangeNotifierOptions>(options => options.Transport == transport));
    }

    [Fact]
    public void Validation_DirectTransportWithCustomComponent_Succeeds() {
        var options = new ProjectionChangeNotifierOptions {
            PubSubName = "custom-pubsub",
            Transport = ProjectionChangeTransport.Direct,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Validation_UndefinedTransport_Fails() {
        var options = new ProjectionChangeNotifierOptions {
            Transport = (ProjectionChangeTransport)999,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("transport");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(17)]
    public void Validation_InvalidMetadataEntryLimit_Fails(int maxEntries) {
        var options = new ProjectionChangeNotifierOptions {
            MaxDetailMetadataEntries = maxEntries,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("MaxDetailMetadataEntries");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(2_049)]
    public void Validation_InvalidMetadataByteLimit_Fails(int maxBytes) {
        var options = new ProjectionChangeNotifierOptions {
            MaxDetailMetadataBytes = maxBytes,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("MaxDetailMetadataBytes");
    }

    /// <summary>Compatibility validation still rejects a blank legacy audience.</summary>
    /// <param name="audience">The blank provenance audience.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validation_BlankProvenanceAudience_Fails(string audience) {
        var options = new ProjectionChangeNotifierOptions {
            ProvenanceAudience = audience,
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("ProvenanceAudience");
    }

    public static TheoryData<string[], string[]> AllowedPublisherCases => new() {
        { [], [ProjectionChangeNotifierOptions.DefaultProvenanceAudience] },
        { ["sample", " reactor "], ["sample", "reactor"] },
        { [" ", ""], [] },
    };

    /// <summary>
    /// Story 5.5: a configured publisher allow-list replaces the EventStore default, trimmed and without blank entries.
    /// A blank-only list yields no publishers, without falling back to the default.
    /// </summary>
    /// <param name="configured">The configured allow-list.</param>
    /// <param name="expected">The effective allow-list.</param>
    [Theory]
    [MemberData(nameof(AllowedPublisherCases))]
    public void GetEffectiveAllowedPublishers_ReplacesTheDefaultWithTheTrimmedConfiguredList(string[] configured, string[] expected) {
        var options = new ProjectionChangeNotifierOptions {
            AllowedPublishers = [.. configured],
        };

        options.GetEffectiveAllowedPublishers().ShouldBe(expected);
    }
}
