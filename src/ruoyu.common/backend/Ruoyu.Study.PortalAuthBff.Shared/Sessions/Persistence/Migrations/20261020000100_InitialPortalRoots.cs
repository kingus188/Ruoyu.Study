using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.Migrations;

[DbContext(typeof(PortalSessionDbContext))]
[Migration("20261020000100_InitialPortalRoots")]
public sealed class InitialPortalRoots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("portal_auth");
        migrationBuilder.CreateTable(
            name: "portal_roots", schema: "portal_auth",
            columns: table => new
            {
                id = table.Column<byte[]>(type: "bytea", nullable: false),
                browser_context_digest = table.Column<byte[]>(type: "bytea", nullable: false),
                issuer = table.Column<byte[]>(type: "bytea", nullable: false),
                subject = table.Column<byte[]>(type: "bytea", nullable: false),
                original_application = table.Column<byte[]>(type: "bytea", nullable: false),
                authentication_epoch = table.Column<byte[]>(type: "bytea", nullable: false),
                credential_version = table.Column<long>(type: "bigint", nullable: false),
                refresh_envelope = table.Column<byte[]>(type: "bytea", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                absolute_deadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_portal_roots", x => x.id);
                table.CheckConstraint("ck_portal_roots_id", "octet_length(id) = 32");
                table.CheckConstraint("ck_portal_roots_browser_context_digest", "octet_length(browser_context_digest) = 32");
                table.CheckConstraint("ck_portal_roots_issuer", "octet_length(issuer) BETWEEN 1 AND 2048");
                table.CheckConstraint("ck_portal_roots_subject", "octet_length(subject) BETWEEN 1 AND 2048");
                table.CheckConstraint("ck_portal_roots_original_application", "octet_length(original_application) BETWEEN 1 AND 2048");
                table.CheckConstraint("ck_portal_roots_authentication_epoch", "octet_length(authentication_epoch) BETWEEN 1 AND 2048");
                table.CheckConstraint("ck_portal_roots_credential_version", "credential_version > 0");
                table.CheckConstraint("ck_portal_roots_status", "status IN (1, 2, 3)");
                table.CheckConstraint("ck_portal_roots_refresh_envelope", "refresh_envelope IS NULL OR (octet_length(refresh_envelope) BETWEEN 2 AND 65536 AND get_byte(refresh_envelope, 0) = 1)");
                table.CheckConstraint("ck_portal_roots_active_envelope", "status <> 1 OR refresh_envelope IS NOT NULL");
                table.CheckConstraint("ck_portal_roots_timestamps", "isfinite(created_at) AND isfinite(absolute_deadline) AND isfinite(updated_at) AND absolute_deadline > created_at AND updated_at >= created_at");
            });
        migrationBuilder.CreateIndex("ix_portal_roots_browser_context_digest", "portal_roots", "browser_context_digest", schema: "portal_auth");
        migrationBuilder.CreateIndex("ix_portal_roots_absolute_deadline", "portal_roots", "absolute_deadline", schema: "portal_auth");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The exclusive lock prevents an insert between the emptiness check and DROP.
        migrationBuilder.Sql("""
            LOCK TABLE portal_auth.portal_roots IN ACCESS EXCLUSIVE MODE;
            DO $guard$ BEGIN
                IF EXISTS (SELECT 1 FROM portal_auth.portal_roots) THEN
                    RAISE EXCEPTION 'Populated Portal roots cannot be downgraded';
                END IF;
            END $guard$;
            """);
        migrationBuilder.DropTable("portal_roots", schema: "portal_auth");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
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
}
