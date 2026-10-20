using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal sealed class PortalSlotConfiguration : IEntityTypeConfiguration<PortalSlot>
{
    public void Configure(EntityTypeBuilder<PortalSlot> entity)
    {
        entity.Property(e => e.ContextDigest).HasColumnName("context_digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.Portal).HasColumnName("portal").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.Generation).HasColumnName("generation").HasColumnType("bigint").IsRequired();
        entity.Property(e => e.Status).HasColumnName("status").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.BindingDigest).HasColumnName("binding_digest").HasColumnType("bytea");
        entity.Property(e => e.RootId).HasColumnName("root_id").HasColumnType("bytea");
        entity.Property(e => e.Issuer).HasColumnName("issuer").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v!), v => PortalStorageEncoding.Decode(v));
        entity.Property(e => e.Subject).HasColumnName("subject").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v!), v => PortalStorageEncoding.Decode(v));
        entity.Property(e => e.AuthenticationEpoch).HasColumnName("authentication_epoch").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v!), v => PortalStorageEncoding.Decode(v));
        entity.Property(e => e.AbsoluteDeadline).HasColumnName("absolute_deadline").HasColumnType("timestamp with time zone").HasConversion(v => v.HasValue ? PortalStorageEncoding.Timestamp(v.Value) : (DateTime?)null, v => v);
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.HasKey(e => new { e.ContextDigest, e.Portal }).HasName("pk_portal_slots");
        entity.HasOne<PortalBrowserContext>().WithMany().HasForeignKey(e => e.ContextDigest).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_slots_context");
        entity.HasOne<PortalRoot>().WithMany().HasForeignKey(e => e.RootId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_slots_root");
        entity.HasIndex(e => e.RootId).HasDatabaseName("ix_portal_slots_root_id");
        entity.ToTable("portal_slots", "portal_auth", table =>
        {
            table.HasCheckConstraint("ck_portal_slots_context_digest", "octet_length(context_digest) = 32");
            table.HasCheckConstraint("ck_portal_slots_portal", "portal IN (1, 2, 3)");
            table.HasCheckConstraint("ck_portal_slots_generation", "generation > 0");
            table.HasCheckConstraint("ck_portal_slots_status", "status IN (1, 2, 3)");
            table.HasCheckConstraint("ck_portal_slots_binding_digest", "binding_digest IS NULL OR octet_length(binding_digest) = 32");
            table.HasCheckConstraint("ck_portal_slots_root_id", "root_id IS NULL OR octet_length(root_id) = 32");
            table.HasCheckConstraint("ck_portal_slots_issuer", "issuer IS NULL OR octet_length(issuer) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_slots_subject", "subject IS NULL OR octet_length(subject) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_slots_epoch", "authentication_epoch IS NULL OR octet_length(authentication_epoch) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_slots_binding", "(status = 1 AND binding_digest IS NULL AND root_id IS NULL AND issuer IS NULL AND subject IS NULL AND authentication_epoch IS NULL AND absolute_deadline IS NULL) OR (status IN (2, 3) AND binding_digest IS NOT NULL AND root_id IS NOT NULL AND issuer IS NOT NULL AND subject IS NOT NULL AND authentication_epoch IS NOT NULL AND absolute_deadline IS NOT NULL)");
            table.HasCheckConstraint("ck_portal_slots_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND updated_at >= created_at AND (absolute_deadline IS NULL OR (isfinite(absolute_deadline) AND absolute_deadline > created_at))");
        });
    }
}
