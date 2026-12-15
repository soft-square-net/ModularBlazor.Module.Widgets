using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Config;

/// <summary>
/// <c>policies</c>: one row per tenant, the current settings. <c>policy_versions</c>: every saved version, written once.
/// The settings are JSON text (unbounded), read and written whole.
/// </summary>
public sealed class WidgetsPolicyConfiguration : IEntityTypeConfiguration<WidgetsPolicy>
{
    public void Configure(EntityTypeBuilder<WidgetsPolicy> policy)
    {
        policy.ToTable("policies");
        policy.HasIndex(p => p.TenantId).IsUnique();
        policy.Property(p => p.Version).IsConcurrencyToken();
        policy.Property(p => p.Document).IsRequired();
        policy.Property(p => p.UpdatedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
        policy.Ignore(p => p.Versions);
        policy.HasMany<WidgetsPolicyVersion>("_versions").WithOne().HasForeignKey(v => v.PolicyId).OnDelete(DeleteBehavior.Cascade);
        policy.Navigation("_versions").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class WidgetsPolicyVersionConfiguration : IEntityTypeConfiguration<WidgetsPolicyVersion>
{
    public void Configure(EntityTypeBuilder<WidgetsPolicyVersion> version)
    {
        version.ToTable("policy_versions");
        version.HasIndex(v => new { v.TenantId, v.Number }).IsUnique();
        version.Property(v => v.Document).IsRequired();
        version.Property(v => v.SavedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
        version.Property(v => v.Comment).HasMaxLength(WidgetsPolicy.CommentMaxLength);
    }
}

/// <summary>Column sizes shared by the mappings.</summary>
public static class DataSchemaConstants
{
    /// <summary>A user id (the token's <c>sub</c>).</summary>
    public const int UserIdLength = 128;
}
