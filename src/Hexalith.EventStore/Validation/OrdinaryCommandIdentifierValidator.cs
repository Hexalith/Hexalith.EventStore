using FluentValidation;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Validation;

/// <summary>Reserves the entire trusted-effect namespace at ordinary command ingress.</summary>
internal sealed class OrdinaryCommandIdentifierValidator : AbstractValidator<SubmitCommandRequest>
{
    /// <summary>Rejection shared by request validation and direct controller submissions.</summary>
    internal const string ReservedNamespaceMessage = "The trusted effect identifier namespace is reserved.";

    /// <summary>Checks both identifiers independently, including incomplete effect identifiers.</summary>
    internal OrdinaryCommandIdentifierValidator()
    {
        RuleFor(request => request.MessageId).Must(IsOrdinary).WithMessage(ReservedNamespaceMessage);
        RuleFor(request => request.IdempotencyKey).Must(IsOrdinary).WithMessage(ReservedNamespaceMessage);
    }

    private static bool IsOrdinary(string? value) => value?.StartsWith("wrk-", StringComparison.Ordinal) != true;
}
