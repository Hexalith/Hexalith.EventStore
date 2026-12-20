using System.CommandLine;

using Hexalith.EventStore.Admin.Abstractions.Deferred;

namespace Hexalith.EventStore.Admin.Cli.Commands.Backup;

/// <summary>
/// Parent command for backup operations.
/// </summary>
public static class BackupCommand {
    /// <summary>Reports only the local capability's approved tracking information.</summary>
    internal static int ReportUnavailable(string capabilityId)
    {
        DeferredCapabilityEntry entry = DeferredCapabilityCatalog.GetRequired(capabilityId);
        Console.Error.WriteLine(AdminDeferredOperationProblem.FormatUnavailableWithTracking(entry.TrackingArtifact, entry.TrackingStory));
        return ExitCodes.Error;
    }

    /// <summary>
    /// Creates the "backup" command with stub subcommands.
    /// </summary>
    public static Command Create(GlobalOptionsBinding binding) {
        _ = binding;
        DeferredCapabilityEntry createCapability = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupCreate);
        DeferredCapabilityEntry restoreCapability = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupRestore);
        DeferredCapabilityEntry listCapability = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.CliBackupList);
        Command command = new("backup", "Backup and restore commands are unavailable in this release");
        command.Subcommands.Add(StubCommands.Create("create", "Create a backup of event streams (unavailable in this release)", createCapability));
        command.Subcommands.Add(StubCommands.Create("restore", "Restore event streams from a backup (unavailable in this release)", restoreCapability));
        command.Subcommands.Add(StubCommands.Create("list", "List available backups (unavailable in this release)", listCapability));
        return command;
    }
}
