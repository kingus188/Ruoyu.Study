using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.Migrations;

[DbContext(typeof(PortalSessionDbContext))]
public sealed class PortalSessionDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) {
        BuildInitialModel(modelBuilder);
        BuildOperationModel(modelBuilder);
    }

    // Frozen initial provider model, independent of the live entity configuration.
    internal static void BuildInitialModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.13").HasAnnotation("Relational:MaxIdentifierLength", 63);
        modelBuilder.UseIdentityByDefaultColumns();
        modelBuilder.Entity("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRoot", entity =>
        {
            entity.Property<byte[]>("Id").HasColumnType("bytea").HasColumnName("id").IsRequired();
            entity.Property<byte[]>("BrowserContextDigest").HasColumnType("bytea").HasColumnName("browser_context_digest").IsRequired();
            entity.Property<byte[]>("Issuer").HasColumnType("bytea").HasColumnName("issuer").IsRequired();
            entity.Property<byte[]>("Subject").HasColumnType("bytea").HasColumnName("subject").IsRequired();
            entity.Property<byte[]>("OriginalApplication").HasColumnType("bytea").HasColumnName("original_application").IsRequired();
            entity.Property<byte[]>("AuthenticationEpoch").HasColumnType("bytea").HasColumnName("authentication_epoch").IsRequired();
            entity.Property<long>("CredentialVersion").HasColumnType("bigint").HasColumnName("credential_version").IsRequired();
            entity.Property<byte[]>("RefreshEnvelope").HasColumnType("bytea").HasColumnName("refresh_envelope");
            entity.Property<int>("Status").HasColumnType("integer").HasColumnName("status").IsRequired();
            entity.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at").IsRequired();
            entity.Property<DateTime>("AbsoluteDeadline").HasColumnType("timestamp with time zone").HasColumnName("absolute_deadline").IsRequired();
            entity.Property<DateTime>("UpdatedAt").HasColumnType("timestamp with time zone").HasColumnName("updated_at").IsRequired();
            entity.HasKey("Id").HasName("pk_portal_roots");
            entity.HasIndex("BrowserContextDigest").HasDatabaseName("ix_portal_roots_browser_context_digest");
            entity.HasIndex("AbsoluteDeadline").HasDatabaseName("ix_portal_roots_absolute_deadline");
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
        });
    }
    // Frozen provider model for the additive operation migration.
    internal static void BuildOperationModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRootOperation", entity =>
        {
            entity.Property<byte[]>("RootId").HasColumnType("bytea").HasColumnName("root_id").IsRequired();
            entity.Property<byte[]>("OperationId").HasColumnType("bytea").HasColumnName("operation_id").IsRequired();
            entity.Property<long>("Fence").HasColumnType("bigint").HasColumnName("fence").IsRequired();
            entity.Property<byte[]>("TargetApplication").HasColumnType("bytea").HasColumnName("target_application").IsRequired();
            entity.Property<long>("CredentialVersion").HasColumnType("bigint").HasColumnName("credential_version").IsRequired();
            entity.Property<int>("State").HasColumnType("integer").HasColumnName("state").IsRequired();
            entity.Property<long?>("ResultVersion").HasColumnType("bigint").HasColumnName("result_version");
            entity.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at").IsRequired();
            entity.Property<DateTime>("UpdatedAt").HasColumnType("timestamp with time zone").HasColumnName("updated_at").IsRequired();
            entity.Property<DateTime>("RecoveryDeadline").HasColumnType("timestamp with time zone").HasColumnName("recovery_deadline").IsRequired();
            entity.HasKey("RootId").HasName("pk_portal_root_operations");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRoot", null).WithOne().HasForeignKey("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRootOperation", "RootId").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_operations_root");
            entity.HasIndex("RecoveryDeadline", "RootId").HasDatabaseName("ix_portal_operations_recovery").HasFilter("state IN (1, 2)");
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
        });
    }
}
