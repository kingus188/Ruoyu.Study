using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal sealed class PortalRootOperationConfiguration : IEntityTypeConfiguration<PortalRootOperation>
{
    public void Configure(EntityTypeBuilder<PortalRootOperation> entity)
    {
        entity.ToTable("portal_root_operations", "portal_auth", table =>
        {
            table.HasCheckConstraint("ck_portal_operations_root_id", "octet_length(root_id) = 32");
            table.HasCheckConstraint("ck_portal_operations_operation_id", "octet_length(operation_id) = 32");
            table.HasCheckConstraint("ck_portal_operations_fence", "fence > 0");
            table.HasCheckConstraint("ck_portal_operations_target_application", "octet_length(target_application) BETWEEN 1 AND 2048");
            table.HasCheckConstraint("ck_portal_operations_credential_version", "credential_version > 0");
            table.HasCheckConstraint("ck_portal_operations_state", "state IN (1, 2, 3, 4, 5, 6, 7)");
            table.HasCheckConstraint("ck_portal_operations_result_version", "(state = 4 AND result_version IS NOT NULL AND result_version > 0 AND (result_version = credential_version OR result_version::numeric = credential_version::numeric + 1)) OR (state <> 4 AND result_version IS NULL)");
            table.HasCheckConstraint("ck_portal_operations_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND isfinite(recovery_deadline) AND updated_at >= created_at AND recovery_deadline > created_at AND recovery_deadline <= created_at + interval '60 seconds'");
        });
        entity.HasKey(e => e.RootId).HasName("pk_portal_root_operations");
        entity.HasOne<PortalRoot>().WithOne().HasForeignKey<PortalRootOperation>(e => e.RootId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_operations_root");
        entity.Property(e => e.RootId).HasColumnName("root_id").HasColumnType("bytea").ValueGeneratedNever().IsRequired();
        entity.Property(e => e.OperationId).HasColumnName("operation_id").HasColumnType("bytea").IsRequired();
        entity.Property(e => e.Fence).HasColumnName("fence").HasColumnType("bigint").IsRequired();
        entity.Property(e => e.TargetApplication).HasColumnName("target_application").HasColumnType("bytea").HasConversion(v => PortalStorageEncoding.Encode(v), v => PortalStorageEncoding.Decode(v)).IsRequired();
        entity.Property(e => e.CredentialVersion).HasColumnName("credential_version").HasColumnType("bigint").IsRequired();
        entity.Property(e => e.State).HasColumnName("state").HasColumnType("integer").HasConversion<int>().IsRequired();
        entity.Property(e => e.ResultVersion).HasColumnName("result_version").HasColumnType("bigint");
        entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.Property(e => e.RecoveryDeadline).HasColumnName("recovery_deadline").HasColumnType("timestamp with time zone").HasConversion(v => PortalStorageEncoding.Timestamp(v), v => v).IsRequired();
        entity.HasIndex(e => new { e.RecoveryDeadline, e.RootId }).HasDatabaseName("ix_portal_operations_recovery").HasFilter("state IN (1, 2)");
    }
}
