using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal sealed class PortalBrowserContextConfiguration : IEntityTypeConfiguration<PortalBrowserContext>
{
    public void Configure(EntityTypeBuilder<PortalBrowserContext> entity)
    {
        entity.Property(e => e.Digest).HasColumnName("digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.Established).HasColumnName("established").HasColumnType("boolean").IsRequired();
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.AbsoluteDeadline).HasColumnName("absolute_deadline").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.HasKey(e => e.Digest).HasName("pk_portal_browser_contexts");
        entity.ToTable("portal_browser_contexts", "portal_auth", table =>
        {
            table.HasCheckConstraint("ck_portal_browser_contexts_digest", "octet_length(digest) = 32");
            table.HasCheckConstraint("ck_portal_browser_contexts_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND isfinite(absolute_deadline) AND updated_at >= created_at AND absolute_deadline > created_at AND (established OR absolute_deadline = created_at + interval '60 seconds')");
        });
    }
}
