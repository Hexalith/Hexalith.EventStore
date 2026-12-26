namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Exception thrown when persisted Admin audit state is malformed, corrupt, or fails structural validation.
/// </summary>
internal sealed class AdminAuditStoreCorruptException : Exception {
    /// <summary>Initializes a new instance of the <see cref="AdminAuditStoreCorruptException"/> class.</summary>
    /// <param name="message">A support-safe diagnostic message.</param>
    /// <param name="innerException">Optional inner serialization or validation failure.</param>
    public AdminAuditStoreCorruptException(string message, Exception? innerException = null)
        : base(message, innerException) {
    }
}
