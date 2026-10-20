using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal sealed class PortalRootConfiguration : IEntityTypeConfiguration<PortalRoot>
{
    public void Configure(EntityTypeBuilder<PortalRoot> entity)
    {
        entity.ToTable("portal_roots", "portal_auth", table =>
        {
            table.HasCheckConstraint("ck_portal_roots_id", "octet_length(id) = 32");
            table.HasCheckConstraint("ck_portal_roots_browser_context_digest", "octet_length(browser_context_digest) = 32");
            table.HasCheckConstraint("ck_portal_roots_issuer", "octet_length(issuer) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_roots_subject", "octet_length(subject) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_roots_original_application", "octet_length(original_application) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_roots_authentication_epoch", "octet_length(authentication_epoch) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_roots_credential_version", "credential_version > 0");
            table.HasCheckConstraint("ck_portal_roots_status", "status IN (1, 2, 3)");
            table.HasCheckConstraint("ck_portal_roots_refresh_envelope", "refresh_envelope IS NULL OR (octet_length(refresh_envelope) BETWEEN 2 AND 65536 AND get_byte(refresh_envelope, 0) = 1)");
            table.HasCheckConstraint("ck_portal_roots_active_envelope", "status <> 1 OR refresh_envelope IS NOT NULL");
            table.HasCheckConstraint("ck_portal_roots_timestamps", "isfinite(created_at) AND isfinite(absolute_deadline) AND isfinite(updated_at) AND absolute_deadline > created_at AND updated_at >= created_at");
        });
        entity.HasKey(e => e.Id).HasName("pk_portal_roots");
        entity.Property(e => e.Id).HasColumnName("id").HasColumnType("bytea").ValueGeneratedNever().IsRequired();
        entity.Property(e => e.BrowserContextDigest).HasColumnName("browser_context_digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.Issuer).HasColumnName("issuer").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.Subject).HasColumnName("subject").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.OriginalApplication).HasColumnName("original_application").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.AuthenticationEpoch).HasColumnName("authentication_epoch").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.CredentialVersion).HasColumnName("credential_version").HasColumnType("bigint").IsRequired();
        entity.Property(e => e.RefreshEnvelope).HasColumnName("refresh_envelope").HasColumnType("bytea");
        entity.Property(e => e.Status).HasColumnName("status").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.AbsoluteDeadline).HasColumnName("absolute_deadline").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.HasIndex(e => e.BrowserContextDigest).HasDatabaseName("ix_portal_roots_browser_context_digest");
        entity.HasIndex(e => e.AbsoluteDeadline).HasDatabaseName("ix_portal_roots_absolute_deadline");
    }
}
