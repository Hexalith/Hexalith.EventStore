using System.CommandLine;

using Hexalith.EventStore.Admin.Abstractions.Deferred;

namespace Hexalith.EventStore.Admin.Cli.Commands;

/// <summary>
/// Factory for placeholder subcommands that report their unavailable state as an error.
/// </summary>
public static class StubCommands {
    /// <summary>
    /// Creates a stub subcommand with the given name, description, and optional deferred tracking metadata.
    /// </summary>
    public static Command Create(string name, string description, DeferredCapabilityEntry? capability = null) {
        Command command = new(name, description);
        string message = AdminDeferredOperationProblem.FormatUnavailableWithTracking(
            capability?.TrackingArtifact,
            capability?.TrackingStory);
        command.SetAction((_, _) => {
            Console.Error.WriteLine(message);
            return Task.FromResult(ExitCodes.Error);
        });
        return command;
    }
}
