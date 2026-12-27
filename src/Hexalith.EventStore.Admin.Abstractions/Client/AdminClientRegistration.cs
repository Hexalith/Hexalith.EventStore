using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Host registration for the shared Admin client.</summary>
public static class AdminClientRegistration
{
    /// <summary>The named client configured by each host.</summary>
    public const string Name = "AdminApi";

    /// <summary>Registers a client without automatic redirects, cookies or URL logging.</summary>
    public static IHttpClientBuilder AddAdminClient(this IServiceCollection services, Action<HttpClient> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddHttpClient(Name, configure)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(static () => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .AddTypedClient<AdminClient>();
    }
}
