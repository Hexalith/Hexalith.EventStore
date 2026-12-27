using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

using Shouldly;

namespace Hexalith.EventStore;

/// <summary>Starts the application entry point and verifies the cause of each configuration refusal.</summary>
internal static class JwtHostStartupConformance
{
    internal static async Task CheckAsync<T>(WebApplicationFactory<T> application, string section)
        where T : class
    {
        foreach ((string environment, bool allow) in new[] { ("Production", true), ("Production", false), ("Staging", false) })
        {
            string secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            using var startupFailures = new HostingStartupFailureCapture();
            await using var factory = application.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                builder.UseSetting("DAPR_HTTP_PORT", "3500");
                builder.UseSetting("APP_API_TOKEN", Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
                builder.ConfigureLogging(logging => logging.AddProvider(startupFailures));
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [section + ":Authority"] = null,
                    [section + ":Issuer"] = "fixture",
                    [section + ":Audience"] = "test-host",
                    [section + ":SigningKey"] = secret,
                    [section + ":AllowedAlgorithms:0"] = "HS256",
                    [section + ":AllowInsecureSymmetricKey"] = allow.ToString(),
                }));
            });
            Exception? failure = Record.Exception(() => { using HttpClient client = factory.CreateClient(); });
            Exception observed = failure.ShouldNotBeNull();
            // DeferredHost.StartAsync can hit ObjectDisposedException('IServiceProvider') when async RunAsync
            // disposes the host after Host.StartAsync throws OptionsValidationException. Use the captured
            // Host startup failure (EventId 11) only when that exact disposal race occurred.
            Exception cause = observed is ObjectDisposedException { ObjectName: "IServiceProvider" }
                && startupFailures.StartupException is not null
                ? startupFailures.StartupException
                : observed;
            string message = cause.ToString();
            message.ShouldContain(environment == "Production" ? "forbidden in Production" : "Development-only", customMessage: message);
            message.ShouldNotContain(secret);
        }
    }

    private sealed class HostingStartupFailureCapture : ILoggerProvider
    {
        private Exception? _startupException;

        internal Exception? StartupException => Volatile.Read(ref _startupException);

        public ILogger CreateLogger(string categoryName)
            => string.Equals(categoryName, "Microsoft.Extensions.Hosting.Internal.Host", StringComparison.Ordinal)
                ? new HostLogger(this)
                : NullLogger.Instance;

        public void Dispose()
        {
        }

        private void Record(EventId eventId, Exception? exception)
        {
            if (eventId.Id == 11 && exception is not null)
            {
                _ = Interlocked.CompareExchange(ref _startupException, exception, null);
            }
        }

        private sealed class HostLogger(HostingStartupFailureCapture owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
                => owner.Record(eventId, exception);
        }

        private sealed class NullLogger : ILogger
        {
            internal static NullLogger Instance { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => false;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
            }
        }
    }
}
