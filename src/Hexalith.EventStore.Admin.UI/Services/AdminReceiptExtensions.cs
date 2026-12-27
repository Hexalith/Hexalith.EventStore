using System.Diagnostics.CodeAnalysis;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;

using Microsoft.FluentUI.AspNetCore.Components;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Refresh after submission without claiming success before terminal evidence.</summary>
internal static class AdminReceiptExtensions
{
    /// <summary>Determines when to close the form and read the updated resource.</summary>
    internal static bool ShouldRefresh([NotNullWhen(true)] this AdminOperationResult? receipt)
        => receipt is { Success: true } or { State: "accepted" or "pending" or "indeterminate" };

    /// <summary>Uses the shared message with the audit operation identity while evidence is pending.</summary>
    internal static Task ShowReceiptAsync(this INotificationService notifications, AdminOperationResult receipt, string confirmed)
        => receipt.Success ? notifications.ShowSuccessAsync(confirmed)
            : notifications.ShowInfoAsync(receipt.Message ?? "Awaiting audit evidence. Refresh to check status.");
}
