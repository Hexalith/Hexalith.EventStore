namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>A closed owner classification with a receipt only for a currently authorized committed intent.</summary>
public sealed record GovernedCommandResponse(GovernedCommandStatus Status, GovernedCommandReceipt? Receipt = null);
