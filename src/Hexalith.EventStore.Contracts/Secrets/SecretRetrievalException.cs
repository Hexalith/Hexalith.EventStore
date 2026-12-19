namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Value-free exception thrown when a logical secret cannot be retrieved, validated, or refreshed.
/// Never carries secret values, token contents, policy contents, or raw provider error responses.
/// </summary>
public sealed class SecretRetrievalException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SecretRetrievalException"/> class.
    /// </summary>
    /// <param name="logicalName">The logical secret name that failed.</param>
    /// <param name="failureCategory">The bounded, value-free failure category.</param>
    /// <param name="message">A safe, value-free error message.</param>
    public SecretRetrievalException(string logicalName, string failureCategory, string message)
        : base(message)
    {
        LogicalName = string.IsNullOrWhiteSpace(logicalName) ? "<unspecified>" : logicalName;
        FailureCategory = string.IsNullOrWhiteSpace(failureCategory) ? "unknown" : failureCategory;
    }

    /// <summary>Gets the store-relative logical secret name.</summary>
    public string LogicalName { get; }

    /// <summary>Gets the bounded, value-free failure category.</summary>
    public string FailureCategory { get; }
}
