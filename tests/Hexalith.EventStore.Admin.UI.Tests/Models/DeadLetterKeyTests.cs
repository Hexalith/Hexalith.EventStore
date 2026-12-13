using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;
using Hexalith.EventStore.Admin.UI.Models;

namespace Hexalith.EventStore.Admin.UI.Tests.Models;

/// <summary>
/// Unit tests for <see cref="DeadLetterKey"/>.
/// </summary>
public class DeadLetterKeyTests
{
    [Fact]
    public void Equality_MatchesWhenTenantIdAndMessageIdMatchOrdinally()
    {
        DeadLetterKey left = new("tenant-a", "msg-001");
        DeadLetterKey right = new("tenant-a", "msg-001");

        left.ShouldBe(right);
        (left == right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void Equality_DoesNotMatchAcrossDifferentTenantsWithSameMessageId()
    {
        DeadLetterKey tenantA = new("tenant-a", "msg-001");
        DeadLetterKey tenantB = new("tenant-b", "msg-001");

        tenantA.ShouldNotBe(tenantB);
        (tenantA != tenantB).ShouldBeTrue();
    }

    [Fact]
    public void Equality_UsesOrdinalCaseSensitiveComparison()
    {
        DeadLetterKey lower = new("tenant-a", "msg-001");
        DeadLetterKey upperTenant = new("Tenant-A", "msg-001");
        DeadLetterKey upperMessage = new("tenant-a", "MSG-001");

        lower.ShouldNotBe(upperTenant);
        lower.ShouldNotBe(upperMessage);
    }

    [Fact]
    public void FromEntry_MapsTenantIdAndMessageId()
    {
        DeadLetterEntry entry = new(
            "msg-001",
            "tenant-a",
            "counter",
            "agg-1",
            "corr-1",
            "Timeout",
            DateTimeOffset.UtcNow,
            1,
            "Hexalith.Counter.Commands.IncrementCounter");

        DeadLetterKey key = DeadLetterKey.FromEntry(entry);

        key.TenantId.ShouldBe("tenant-a");
        key.MessageId.ShouldBe("msg-001");
    }

    [Fact]
    public void FromEntry_ThrowsWhenEntryIsNull() =>
        Should.Throw<ArgumentNullException>(() => DeadLetterKey.FromEntry(null!));
}
