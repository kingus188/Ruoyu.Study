using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.Migrations;

[DbContext(typeof(PortalSessionDbContext))]
[Migration("20261020000300_PortalBrowserBindings")]
public sealed class PortalBrowserBindings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "portal_browser_contexts", schema: "portal_auth", columns: table => new
        {
            digest = table.Column<byte[]>(type: "bytea", nullable: false),
            established = table.Column<bool>(type: "boolean", nullable: false),
            created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            absolute_deadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
        }, constraints: table =>
        {
            table.PrimaryKey("pk_portal_browser_contexts", x => x.digest);
            table.CheckConstraint("ck_portal_browser_contexts_digest", "octet_length(digest) = 32");
            table.CheckConstraint("ck_portal_browser_contexts_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND isfinite(absolute_deadline) AND updated_at >= created_at AND absolute_deadline > created_at AND (established OR absolute_deadline = created_at + interval '60 seconds')");
        });
        migrationBuilder.CreateTable(name: "portal_slots", schema: "portal_auth", columns: table => new
        {
            context_digest = table.Column<byte[]>(type: "bytea", nullable: false),
            portal = table.Column<int>(type: "integer", nullable: false),
            generation = table.Column<long>(type: "bigint", nullable: false),
            status = table.Column<int>(type: "integer", nullable: false),
            binding_digest = table.Column<byte[]>(type: "bytea", nullable: true),
            root_id = table.Column<byte[]>(type: "bytea", nullable: true),
            issuer = table.Column<byte[]>(type: "bytea", nullable: true),
            subject = table.Column<byte[]>(type: "bytea", nullable: true),
            authentication_epoch = table.Column<byte[]>(type: "bytea", nullable: true),
            absolute_deadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
        }, constraints: table =>
        {
            table.PrimaryKey("pk_portal_slots", x => new { x.context_digest, x.portal });
            table.ForeignKey("fk_portal_slots_context", x => x.context_digest, "portal_browser_contexts", "digest", "portal_auth", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("fk_portal_slots_root", x => x.root_id, "portal_roots", "id", "portal_auth", onDelete: ReferentialAction.Restrict);
            table.CheckConstraint("ck_portal_slots_context_digest", "octet_length(context_digest) = 32");
            table.CheckConstraint("ck_portal_slots_portal", "portal IN (1, 2, 3)");
            table.CheckConstraint("ck_portal_slots_generation", "generation > 0");
            table.CheckConstraint("ck_portal_slots_status", "status IN (1, 2, 3)");
            table.CheckConstraint("ck_portal_slots_binding_digest", "binding_digest IS NULL OR octet_length(binding_digest) = 32");
            table.CheckConstraint("ck_portal_slots_root_id", "root_id IS NULL OR octet_length(root_id) = 32");
            table.CheckConstraint("ck_portal_slots_issuer", "issuer IS NULL OR octet_length(issuer) BETWEEN 1 AND 2048");
            table.CheckConstraint("ck_portal_slots_subject", "subject IS NULL OR octet_length(subject) BETWEEN 1 AND 2048");
            table.CheckConstraint("ck_portal_slots_epoch", "authentication_epoch IS NULL OR octet_length(authentication_epoch) BETWEEN 1 AND 2048");
            table.CheckConstraint("ck_portal_slots_binding", "(status = 1 AND binding_digest IS NULL AND root_id IS NULL AND issuer IS NULL AND subject IS NULL AND authentication_epoch IS NULL AND absolute_deadline IS NULL) OR (status IN (2, 3) AND binding_digest IS NOT NULL AND root_id IS NOT NULL AND issuer IS NOT NULL AND subject IS NOT NULL AND authentication_epoch IS NOT NULL AND absolute_deadline IS NOT NULL)");
            table.CheckConstraint("ck_portal_slots_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND updated_at >= created_at AND (absolute_deadline IS NULL OR (isfinite(absolute_deadline) AND absolute_deadline > created_at))");
        });
        migrationBuilder.CreateIndex("ix_portal_slots_root_id", "portal_slots", "root_id", schema: "portal_auth");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE portal_auth.portal_browser_contexts, portal_auth.portal_slots IN ACCESS EXCLUSIVE MODE;
            DO $guard$ BEGIN
                IF EXISTS (SELECT 1 FROM portal_auth.portal_browser_contexts) OR EXISTS (SELECT 1 FROM portal_auth.portal_slots) THEN
                    RAISE EXCEPTION 'Populated Portal bindings cannot be downgraded';
                END IF;
            END $guard$;
            """);
        migrationBuilder.DropTable("portal_slots", schema: "portal_auth");
        migrationBuilder.DropTable("portal_browser_contexts", schema: "portal_auth");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        BuildInitialModel(modelBuilder);
        BuildOperationModel(modelBuilder);
        BuildBindingModel(modelBuilder);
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
    // Frozen provider model for browser contexts and current Portal slots.
    internal static void BuildBindingModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalBrowserContext", entity =>
        {
            entity.Property<byte[]> ("Digest").HasColumnType("bytea").HasColumnName("digest").IsRequired();
            entity.Property<bool> ("Established").HasColumnType("boolean").HasColumnName("established").IsRequired();
            entity.Property<DateTime> ("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at").IsRequired();
            entity.Property<DateTime> ("UpdatedAt").HasColumnType("timestamp with time zone").HasColumnName("updated_at").IsRequired();
            entity.Property<DateTime> ("AbsoluteDeadline").HasColumnType("timestamp with time zone").HasColumnName("absolute_deadline").IsRequired();
            entity.HasKey("Digest").HasName("pk_portal_browser_contexts");
            entity.ToTable("portal_browser_contexts", "portal_auth", table =>
            {
                table.HasCheckConstraint("ck_portal_browser_contexts_digest", "octet_length(digest) = 32");
                table.HasCheckConstraint("ck_portal_browser_contexts_timestamps", "isfinite(created_at) AND isfinite(updated_at) AND isfinite(absolute_deadline) AND updated_at >= created_at AND absolute_deadline > created_at AND (established OR absolute_deadline = created_at + interval '60 seconds')");
            });
        });
        modelBuilder.Entity("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalSlot", entity =>
        {
            entity.Property<byte[]> ("ContextDigest").HasColumnType("bytea").HasColumnName("context_digest").IsRequired();
            entity.Property<int> ("Portal").HasColumnType("integer").HasColumnName("portal").IsRequired();
            entity.Property<long> ("Generation").HasColumnType("bigint").HasColumnName("generation").IsRequired();
            entity.Property<int> ("Status").HasColumnType("integer").HasColumnName("status").IsRequired();
            entity.Property<byte[]> ("BindingDigest").HasColumnType("bytea").HasColumnName("binding_digest");
            entity.Property<byte[]> ("RootId").HasColumnType("bytea").HasColumnName("root_id");
            entity.Property<byte[]> ("Issuer").HasColumnType("bytea").HasColumnName("issuer");
            entity.Property<byte[]> ("Subject").HasColumnType("bytea").HasColumnName("subject");
            entity.Property<byte[]> ("AuthenticationEpoch").HasColumnType("bytea").HasColumnName("authentication_epoch");
            entity.Property<DateTime?> ("AbsoluteDeadline").HasColumnType("timestamp with time zone").HasColumnName("absolute_deadline");
            entity.Property<DateTime> ("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at").IsRequired();
            entity.Property<DateTime> ("UpdatedAt").HasColumnType("timestamp with time zone").HasColumnName("updated_at").IsRequired();
            entity.HasKey("ContextDigest", "Portal").HasName("pk_portal_slots");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalBrowserContext", null).WithMany().HasForeignKey("ContextDigest").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_slots_context");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRoot", null).WithMany().HasForeignKey("RootId").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_slots_root");
            entity.HasIndex("RootId").HasDatabaseName("ix_portal_slots_root_id");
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
        });
    }
}
