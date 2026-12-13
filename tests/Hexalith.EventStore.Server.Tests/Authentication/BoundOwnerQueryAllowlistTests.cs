using Hexalith.EventStore.Authentication;

using Microsoft.Extensions.Configuration;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>
/// Unit tests for <see cref="BoundOwnerQueryAllowlist"/>.
/// </summary>
public sealed class BoundOwnerQueryAllowlistTests
{
    /// <summary>
    /// Verifies that <see cref="BoundOwnerQueryAllowlist.FormatEntry"/> formats valid domain and query type pairs
    /// and rejects invalid domains or query types.
    /// </summary>
    [Fact]
    public void FormatEntry_ValidatesInputsAndFormatsCanonicalPair()
    {
        BoundOwnerQueryAllowlist.FormatEntry("tenants", "ResolveTenantOwnerAuthority")
            .ShouldBe("tenants:ResolveTenantOwnerAuthority");
        BoundOwnerQueryAllowlist.FormatEntry("a", "Hexalith.Folders.Queries.AuthorizeFolderRead.v1")
            .ShouldBe("a:Hexalith.Folders.Queries.AuthorizeFolderRead.v1");

        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry(string.Empty, "Query"));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("Tenants", "Query"));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("tenants:extra", "Query"));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("tenants", string.Empty));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("tenants", "Query:Extra"));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("tenants", "Query Name"));
        _ = Should.Throw<ArgumentException>(() => BoundOwnerQueryAllowlist.FormatEntry("tenants", "*"));
    }

    /// <summary>
    /// Verifies that <see cref="BoundOwnerQueryAllowlist.IsAllowed(IConfiguration?, string?, string?, string?)"/>
    /// authorizes only exact configured <c>(domain, queryType)</c> pairs per caller.
    /// </summary>
    [Fact]
    public void IsAllowed_ConfigurationOverload_ScopesPermissionsByCallerDomainAndQueryType()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{BoundOwnerQueryAllowlist.ConfigurationKeyPrefix}projects"] =
                    "tenants:ResolveTenantOwnerAuthority, folders:AuthorizeFolderRead",
                [$"{BoundOwnerQueryAllowlist.ConfigurationKeyPrefix}legacy"] =
                    "ResolveTenantOwnerAuthority",
            })
            .Build();

        BoundOwnerQueryAllowlist.IsAllowed(configuration, "projects", "tenants", "ResolveTenantOwnerAuthority")
            .ShouldBeTrue();
        BoundOwnerQueryAllowlist.IsAllowed(configuration, "projects", "folders", "AuthorizeFolderRead")
            .ShouldBeTrue();

        BoundOwnerQueryAllowlist.IsAllowed(configuration, "projects", "folders", "ResolveTenantOwnerAuthority")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed(configuration, "projects", "tenants", "AuthorizeFolderRead")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed(configuration, "other", "tenants", "ResolveTenantOwnerAuthority")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed(configuration, "legacy", "tenants", "ResolveTenantOwnerAuthority")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed(configuration, null, "tenants", "ResolveTenantOwnerAuthority")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed((IConfiguration?)null, "projects", "tenants", "ResolveTenantOwnerAuthority")
            .ShouldBeFalse();
    }

    /// <summary>
    /// Verifies that oversized or non-canonical request domains and query types fail closed.
    /// </summary>
    [Fact]
    public void IsAllowed_InvalidRequestedDomainOrQueryType_ReturnsFalse()
    {
        string oversizedDomain = new('a', 65);
        string oversizedQueryType = new('q', 301);
        string validMaxDomain = new('a', 64);
        string validMaxQueryType = new('q', 300);

        BoundOwnerQueryAllowlist.IsAllowed($"{validMaxDomain}:{validMaxQueryType}", validMaxDomain, validMaxQueryType)
            .ShouldBeTrue();
        BoundOwnerQueryAllowlist.IsAllowed($"{oversizedDomain}:Query", oversizedDomain, "Query")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed($"tenants:{oversizedQueryType}", "tenants", oversizedQueryType)
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed("tenants:Query", "tenants ", "Query")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed("tenants:Query", "tenants", "Query ")
            .ShouldBeFalse();
        BoundOwnerQueryAllowlist.IsAllowed("tenants:Query", "tenants", "Query:Extra")
            .ShouldBeFalse();
    }
}
