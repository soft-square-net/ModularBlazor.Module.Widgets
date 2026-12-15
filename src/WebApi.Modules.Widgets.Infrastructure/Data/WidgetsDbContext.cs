using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "widgets" in each tenant's database (table prefix on engines without schemas).
/// The platform's <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the
/// tenant on save and dispatches domain events. The entity mappings are the <c>IEntityTypeConfiguration</c> classes in
/// <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// </summary>
public sealed class WidgetsDbContext(DbContextOptions<WidgetsDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "widgets";

    /// <summary>The platform's integration outbox: the module publishes <c>widgets.changed.v1</c>.</summary>
    protected override bool UsesIntegrationEvents => true;

    public DbSet<WidgetsPolicy> Policies => Set<WidgetsPolicy>();
    public DbSet<WidgetsPolicyVersion> PolicyVersions => Set<WidgetsPolicyVersion>();
    public DbSet<PostOverride> PostOverrides => Set<PostOverride>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
