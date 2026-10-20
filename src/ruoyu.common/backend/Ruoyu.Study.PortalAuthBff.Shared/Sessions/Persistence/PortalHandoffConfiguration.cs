using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal sealed class PortalHandoffConfiguration : IEntityTypeConfiguration<PortalHandoff>
{
    public void Configure(EntityTypeBuilder<PortalHandoff> entity)
    {
        entity.Property(e => e.HandleDigest).HasColumnName("handle_digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.ContextDigest).HasColumnName("context_digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.SourcePortal).HasColumnName("source_portal").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.SourceBindingDigest).HasColumnName("source_binding_digest").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.SourceGeneration).HasColumnName("source_generation").HasColumnType("bigint").IsRequired();
        entity.Property(e => e.RootId).HasColumnName("root_id").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.Issuer).HasColumnName("issuer").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.Subject).HasColumnName("subject").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.AuthenticationEpoch).HasColumnName("authentication_epoch").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.TargetPortal).HasColumnName("target_portal").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.TargetApplication).HasColumnName("target_application").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.SourceDeadline).HasColumnName("source_deadline").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.HandleDeadline).HasColumnName("handle_deadline").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.State).HasColumnName("state").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.TargetGeneration).HasColumnName("target_generation").HasColumnType("bigint");
        entity.Property(e => e.TargetBindingDigest).HasColumnName("target_binding_digest").HasColumnType("bytea");
        entity.Property(e => e.OperationId).HasColumnName("operation_id").HasColumnType("bytea");
        entity.Property(e => e.OperationFence).HasColumnName("operation_fence").HasColumnType("bigint");
        entity.Property(e => e.CredentialVersion).HasColumnName("credential_version").HasColumnType("bigint");
        entity.Property(e => e.NewBindingDigest).HasColumnName("new_binding_digest").HasColumnType("bytea");
        entity.Property(e => e.NewGeneration).HasColumnName("new_generation").HasColumnType("bigint");
        entity.Property(e => e.CompletionDigest).HasColumnName("completion_digest").HasColumnType("bytea");
        entity.Property(e => e.CompletionEnvelope).HasColumnName("completion_envelope").HasColumnType("bytea");
        entity.Property(e => e.ProtectionVersion).HasColumnName("protection_version").HasColumnType("bigint");
        entity.Property(e => e.SessionDeadline).HasColumnName("session_deadline").HasColumnType("timestamp with time zone").HasConversion(v => v.HasValue ? PortalStorageEncoding.Timestamp(v.Value) : (DateTime?)null, v => v);
        entity.Property(e => e.CompletionDeadline).HasColumnName("completion_deadline").HasColumnType("timestamp with time zone").HasConversion(v => v.HasValue ? PortalStorageEncoding.Timestamp(v.Value) : (DateTime?)null, v => v);
        entity.Property(e => e.CompletedAt).HasColumnName("completed_at").HasColumnType("timestamp with time zone").HasConversion(v => v.HasValue ? PortalStorageEncoding.Timestamp(v.Value) : (DateTime?)null, v => v);
        entity.Property(e => e.Consumed).HasColumnName("consumed").HasColumnType("boolean").IsRequired();
        entity.HasKey(e => e.HandleDigest).HasName("pk_portal_handoffs");
        entity.HasOne<PortalRoot>().WithMany().HasForeignKey(e => e.RootId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_root");
        entity.HasOne<PortalBrowserContext>().WithMany().HasForeignKey(e => e.ContextDigest).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_context");
        entity.HasOne<PortalSlot>().WithMany().HasForeignKey(e => new { e.ContextDigest, e.SourcePortal }).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_source_slot");
        entity.HasOne<PortalSlot>().WithMany().HasForeignKey(e => new { e.ContextDigest, e.TargetPortal }).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_target_slot");
        entity.HasIndex(e => new { e.ContextDigest, e.SourcePortal }).HasDatabaseName("ix_portal_handoffs_source_slot");
        entity.HasIndex(e => new { e.ContextDigest, e.TargetPortal }).HasDatabaseName("ix_portal_handoffs_target_slot");
        entity.HasIndex(e => e.ContextDigest).HasDatabaseName("ix_portal_handoffs_context");
        entity.HasIndex(e => e.RootId).HasDatabaseName("ix_portal_handoffs_root");
        entity.HasIndex(e => e.OperationId).HasDatabaseName("ix_portal_handoffs_operation").IsUnique();
        entity.HasIndex(e => e.CompletionDigest).HasDatabaseName("ix_portal_handoffs_completion").IsUnique();
        entity.HasIndex(e => new { e.ContextDigest, e.SourcePortal, e.SourceGeneration }).HasDatabaseName("ix_portal_handoffs_source").IsUnique().HasFilter("state IN (1, 2)");
        entity.ToTable("portal_handoffs", "portal_auth", table =>
        {
            table.HasCheckConstraint("ck_portal_handoffs_handle_digest", "octet_length(handle_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_context_digest", "octet_length(context_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_source_binding_digest", "octet_length(source_binding_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_source_generation", "source_generation > 0");
            table.HasCheckConstraint("ck_portal_handoffs_root_id", "octet_length(root_id) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_issuer", "octet_length(issuer) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_handoffs_subject", "octet_length(subject) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_handoffs_authentication_epoch", "octet_length(authentication_epoch) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_handoffs_target_application", "octet_length(target_application) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_handoffs_target_generation", "target_generation IS NULL OR target_generation > 0");
            table.HasCheckConstraint("ck_portal_handoffs_target_binding_digest", "target_binding_digest IS NULL OR octet_length(target_binding_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_operation_id", "operation_id IS NULL OR octet_length(operation_id) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_operation_fence", "operation_fence IS NULL OR operation_fence > 0");
            table.HasCheckConstraint("ck_portal_handoffs_credential_version", "credential_version IS NULL OR credential_version > 0");
            table.HasCheckConstraint("ck_portal_handoffs_new_binding_digest", "new_binding_digest IS NULL OR octet_length(new_binding_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_new_generation", "new_generation IS NULL OR new_generation > 0");
            table.HasCheckConstraint("ck_portal_handoffs_completion_digest", "completion_digest IS NULL OR octet_length(completion_digest) = 32");
            table.HasCheckConstraint("ck_portal_handoffs_protection_version", "protection_version IS NULL OR protection_version > 0");
            table.HasCheckConstraint("ck_portal_handoffs_portals", "source_portal IN (1, 2, 3) AND target_portal IN (1, 2, 3) AND source_portal <> target_portal");
            table.HasCheckConstraint("ck_portal_handoffs_state", "state IN (1, 2, 3, 4, 5)");
            table.HasCheckConstraint("ck_portal_handoffs_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND isfinite(source_deadline) AND isfinite(handle_deadline) AND updated_at >= created_at AND source_deadline > created_at AND handle_deadline > created_at AND handle_deadline <= source_deadline AND handle_deadline <= created_at + interval '60 seconds'");
            table.HasCheckConstraint("ck_portal_handoffs_claim", "(operation_id IS NULL AND operation_fence IS NULL AND credential_version IS NULL AND target_generation IS NULL AND target_binding_digest IS NULL AND state IN (1, 4, 5)) OR (operation_id IS NOT NULL AND operation_fence IS NOT NULL AND credential_version IS NOT NULL AND target_generation IS NOT NULL AND state IN (2, 3, 4, 5))");
            table.HasCheckConstraint("ck_portal_handoffs_envelope", "completion_envelope IS NULL OR (octet_length(completion_envelope) BETWEEN 2 AND 65536 AND get_byte(completion_envelope, 0) = 1)");
            table.HasCheckConstraint("ck_portal_handoffs_completion", "(state <> 3 AND new_binding_digest IS NULL AND new_generation IS NULL AND completion_digest IS NULL AND protection_version IS NULL AND session_deadline IS NULL AND completion_deadline IS NULL AND completed_at IS NULL AND completion_envelope IS NULL AND NOT consumed) OR (state = 3 AND new_binding_digest IS NOT NULL AND new_generation IS NOT NULL AND completion_digest IS NOT NULL AND protection_version IS NOT NULL AND session_deadline IS NOT NULL AND completion_deadline IS NOT NULL AND completed_at IS NOT NULL AND ((NOT consumed AND completion_envelope IS NOT NULL) OR (consumed AND completion_envelope IS NULL)) AND new_generation::numeric = target_generation::numeric + 1 AND isfinite(session_deadline) AND isfinite(completion_deadline) AND isfinite(completed_at) AND completed_at >= created_at AND completed_at < handle_deadline AND session_deadline <= source_deadline AND completion_deadline > completed_at AND completion_deadline <= session_deadline AND completion_deadline <= completed_at + interval '60 seconds')");
        });
    }
}
