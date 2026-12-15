using soft.square.net.WebApi.Contracts.Tenancy;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests;

/// <summary>A resolved tenant (the interface's <c>Required</c> is a default member, which a substitute would not run).</summary>
public sealed class TestTenant(string id = "acme") : ITenantContext
{
    public TenantInfo? Tenant { get; } = new(id, id, TenantStatus.Active, [], "", "");
    public string? ResolvedBy => "test";
}
