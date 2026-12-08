using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Minimal <see cref="IHostEnvironment"/> stub avoiding per-fixture NSubstitute dynamic proxy allocation.</summary>
internal sealed class RouteCatalogHostEnvironmentStub(string environmentName) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = environmentName;

    public string ApplicationName { get; set; } = string.Empty;

    public string ContentRootPath { get; set; } = string.Empty;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
