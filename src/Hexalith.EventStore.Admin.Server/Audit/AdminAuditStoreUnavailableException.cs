namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Exception thrown when the durable Admin audit store is unavailable, timed out, or failed readback proof.
/// </summary>
internal sealed class AdminAuditStoreUnavailableException : Exception {
    /// <summary>Initializes a new instance of the <see cref="AdminAuditStoreUnavailableException"/> class.</summary>
    /// <param name="message">A support-safe diagnostic message.</param>
    /// <param name="innerException">Optional underlying transport or store failure.</param>
    public AdminAuditStoreUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException) {
    }
}
