using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Config;

/// <summary><c>post_overrides</c>: one row per tenant and post that has something switched off; the choices are small JSON text.</summary>
public sealed class PostOverrideConfiguration : IEntityTypeConfiguration<PostOverride>
{
    public void Configure(EntityTypeBuilder<PostOverride> row)
    {
        row.ToTable("post_overrides");
        row.HasIndex(o => new { o.TenantId, o.PostPublicId }).IsUnique();
        row.Property(o => o.PostPublicId).IsRequired().HasMaxLength(PostOverride.PostIdMaxLength);
        row.Property(o => o.Version).IsConcurrencyToken();
        row.Property(o => o.Document).IsRequired();
        row.Property(o => o.UpdatedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
    }
}
