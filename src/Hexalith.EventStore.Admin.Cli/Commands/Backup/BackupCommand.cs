using System.CommandLine;

using Hexalith.EventStore.Admin.Abstractions.Deferred;

namespace Hexalith.EventStore.Admin.Cli.Commands.Backup;

/// <summary>
/// Parent command for backup operations.
/// </summary>
public static class BackupCommand {
    /// <summary>
    /// Creates the "backup" command with stub subcommands.
    /// </summary>
    public static Command Create(GlobalOptionsBinding binding) {
        _ = binding;
        DeferredCapabilityEntry createCapability = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupCreate);
        DeferredCapabilityEntry restoreCapability = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupRestore);
        Command command = new("backup", "Backup and restore commands are unavailable in this release");
        command.Subcommands.Add(StubCommands.Create("create", "Create a backup of event streams (unavailable in this release)", createCapability));
        command.Subcommands.Add(StubCommands.Create("restore", "Restore event streams from a backup (unavailable in this release)", restoreCapability));
        command.Subcommands.Add(StubCommands.Create("list", "List available backups (unavailable in this release)", createCapability));
        return command;
    }
}
