using Microsoft.Extensions.Time.Testing;

namespace Hexalith.EventStore.PayloadProtection.Tests;

/// <summary>Advances UTC, monotonic timestamps and operation deadline timers together under test control.</summary>
internal sealed class LifecycleTestClock() : FakeTimeProvider(new DateTimeOffset(2026, 10, 23, 0, 0, 0, TimeSpan.Zero));
