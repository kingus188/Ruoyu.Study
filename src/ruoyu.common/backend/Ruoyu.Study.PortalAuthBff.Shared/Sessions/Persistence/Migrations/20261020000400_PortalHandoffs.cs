using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.Migrations;

[DbContext(typeof(PortalSessionDbContext))]
[Migration("20261020000400_PortalHandoffs")]
public sealed class PortalHandoffs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE portal_auth.portal_handoffs (
            handle_digest bytea NOT NULL,
            context_digest bytea NOT NULL,
            source_portal integer NOT NULL,
            source_binding_digest bytea NOT NULL,
            source_generation bigint NOT NULL,
            root_id bytea NOT NULL,
            issuer bytea NOT NULL,
            subject bytea NOT NULL,
            authentication_epoch bytea NOT NULL,
            target_portal integer NOT NULL,
            target_application bytea NOT NULL,
            source_deadline timestamp with time zone NOT NULL,
            created_at timestamp with time zone NOT NULL,
            updated_at timestamp with time zone NOT NULL,
            handle_deadline timestamp with time zone NOT NULL,
            state integer NOT NULL,
            target_generation bigint,
            target_binding_digest bytea,
            operation_id bytea,
            operation_fence bigint,
            credential_version bigint,
            new_binding_digest bytea,
            new_generation bigint,
            completion_digest bytea,
            completion_envelope bytea,
            protection_version bigint,
            session_deadline timestamp with time zone,
            completion_deadline timestamp with time zone,
            completed_at timestamp with time zone,
            consumed boolean NOT NULL,
            CONSTRAINT pk_portal_handoffs PRIMARY KEY (handle_digest),
            CONSTRAINT fk_portal_handoffs_root FOREIGN KEY (root_id) REFERENCES portal_auth.portal_roots(id) ON DELETE RESTRICT,
            CONSTRAINT fk_portal_handoffs_context FOREIGN KEY (context_digest) REFERENCES portal_auth.portal_browser_contexts(digest) ON DELETE RESTRICT,
            CONSTRAINT fk_portal_handoffs_source_slot FOREIGN KEY (context_digest,source_portal) REFERENCES portal_auth.portal_slots(context_digest,portal) ON DELETE RESTRICT,
            CONSTRAINT fk_portal_handoffs_target_slot FOREIGN KEY (context_digest,target_portal) REFERENCES portal_auth.portal_slots(context_digest,portal) ON DELETE RESTRICT,
            CONSTRAINT ck_portal_handoffs_handle_digest CHECK (octet_length(handle_digest) = 32),
            CONSTRAINT ck_portal_handoffs_context_digest CHECK (octet_length(context_digest) = 32),
            CONSTRAINT ck_portal_handoffs_source_binding_digest CHECK (octet_length(source_binding_digest) = 32),
            CONSTRAINT ck_portal_handoffs_source_generation CHECK (source_generation > 0),
            CONSTRAINT ck_portal_handoffs_root_id CHECK (octet_length(root_id) = 32),
            CONSTRAINT ck_portal_handoffs_issuer CHECK (octet_length(issuer) BETWEEN 1 AND 2048),
            CONSTRAINT ck_portal_handoffs_subject CHECK (octet_length(subject) BETWEEN 1 AND 2048),
            CONSTRAINT ck_portal_handoffs_authentication_epoch CHECK (octet_length(authentication_epoch) BETWEEN 1 AND 2048),
            CONSTRAINT ck_portal_handoffs_target_application CHECK (octet_length(target_application) BETWEEN 1 AND 2048),
            CONSTRAINT ck_portal_handoffs_target_generation CHECK (target_generation IS NULL OR target_generation > 0),
            CONSTRAINT ck_portal_handoffs_target_binding_digest CHECK (target_binding_digest IS NULL OR octet_length(target_binding_digest) = 32),
            CONSTRAINT ck_portal_handoffs_operation_id CHECK (operation_id IS NULL OR octet_length(operation_id) = 32),
            CONSTRAINT ck_portal_handoffs_operation_fence CHECK (operation_fence IS NULL OR operation_fence > 0),
            CONSTRAINT ck_portal_handoffs_credential_version CHECK (credential_version IS NULL OR credential_version > 0),
            CONSTRAINT ck_portal_handoffs_new_binding_digest CHECK (new_binding_digest IS NULL OR octet_length(new_binding_digest) = 32),
            CONSTRAINT ck_portal_handoffs_new_generation CHECK (new_generation IS NULL OR new_generation > 0),
            CONSTRAINT ck_portal_handoffs_completion_digest CHECK (completion_digest IS NULL OR octet_length(completion_digest) = 32),
            CONSTRAINT ck_portal_handoffs_protection_version CHECK (protection_version IS NULL OR protection_version > 0),
            CONSTRAINT ck_portal_handoffs_portals CHECK (source_portal IN (1, 2, 3) AND target_portal IN (1, 2, 3) AND source_portal <> target_portal),
            CONSTRAINT ck_portal_handoffs_state CHECK (state IN (1, 2, 3, 4, 5)),
            CONSTRAINT ck_portal_handoffs_timestamps CHECK (isfinite(created_at) AND isfinite(updated_at) AND isfinite(source_deadline) AND isfinite(handle_deadline) AND updated_at >= created_at AND source_deadline > created_at AND handle_deadline > created_at AND handle_deadline <= source_deadline AND handle_deadline <= created_at + interval '60 seconds'),
            CONSTRAINT ck_portal_handoffs_claim CHECK ((operation_id IS NULL AND operation_fence IS NULL AND credential_version IS NULL AND target_generation IS NULL AND target_binding_digest IS NULL AND state IN (1, 4, 5)) OR (operation_id IS NOT NULL AND operation_fence IS NOT NULL AND credential_version IS NOT NULL AND target_generation IS NOT NULL AND state IN (2, 3, 4, 5))),
            CONSTRAINT ck_portal_handoffs_envelope CHECK (completion_envelope IS NULL OR (octet_length(completion_envelope) BETWEEN 2 AND 65536 AND get_byte(completion_envelope, 0) = 1)),
            CONSTRAINT ck_portal_handoffs_completion CHECK ((state <> 3 AND new_binding_digest IS NULL AND new_generation IS NULL AND completion_digest IS NULL AND protection_version IS NULL AND session_deadline IS NULL AND completion_deadline IS NULL AND completed_at IS NULL AND completion_envelope IS NULL AND NOT consumed) OR (state = 3 AND new_binding_digest IS NOT NULL AND new_generation IS NOT NULL AND completion_digest IS NOT NULL AND protection_version IS NOT NULL AND session_deadline IS NOT NULL AND completion_deadline IS NOT NULL AND completed_at IS NOT NULL AND ((NOT consumed AND completion_envelope IS NOT NULL) OR (consumed AND completion_envelope IS NULL)) AND new_generation::numeric = target_generation::numeric + 1 AND isfinite(session_deadline) AND isfinite(completion_deadline) AND isfinite(completed_at) AND completed_at >= created_at AND completed_at < handle_deadline AND session_deadline <= source_deadline AND completion_deadline > completed_at AND completion_deadline <= session_deadline AND completion_deadline <= completed_at + interval '60 seconds'))
        );
        CREATE INDEX ix_portal_handoffs_context ON portal_auth.portal_handoffs (context_digest);
        CREATE INDEX ix_portal_handoffs_root ON portal_auth.portal_handoffs (root_id);
        CREATE UNIQUE INDEX ix_portal_handoffs_operation ON portal_auth.portal_handoffs (operation_id);
        CREATE UNIQUE INDEX ix_portal_handoffs_completion ON portal_auth.portal_handoffs (completion_digest);
        CREATE UNIQUE INDEX ix_portal_handoffs_source ON portal_auth.portal_handoffs (context_digest, source_portal, source_generation) WHERE state IN (1, 2);
        CREATE INDEX ix_portal_handoffs_source_slot ON portal_auth.portal_handoffs (context_digest, source_portal);
        CREATE INDEX ix_portal_handoffs_target_slot ON portal_auth.portal_handoffs (context_digest, target_portal);
        """);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE portal_auth.portal_handoffs IN ACCESS EXCLUSIVE MODE;
        DO $guard$ BEGIN
            IF EXISTS (SELECT 1 FROM portal_auth.portal_handoffs) THEN
                RAISE EXCEPTION 'Populated Portal handoffs cannot be downgraded';
            END IF;
        END $guard$;
        DROP TABLE portal_auth.portal_handoffs;
        """);
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        BuildInitialModel(modelBuilder);
        BuildOperationModel(modelBuilder);
        BuildBindingModel(modelBuilder);
        BuildHandoffModel(modelBuilder);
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
    // Frozen provider model for one-time handoffs and completion.
    internal static void BuildHandoffModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalHandoff", entity =>
        {
            entity.Property<byte[]>("HandleDigest").HasColumnName("handle_digest").HasColumnType("bytea").IsRequired();
            entity.Property<byte[]>("ContextDigest").HasColumnName("context_digest").HasColumnType("bytea").IsRequired();
            entity.Property<int>("SourcePortal").HasColumnName("source_portal").HasColumnType("integer").IsRequired();
            entity.Property<byte[]>("SourceBindingDigest").HasColumnName("source_binding_digest").HasColumnType("bytea").IsRequired();
            entity.Property<long>("SourceGeneration").HasColumnName("source_generation").HasColumnType("bigint").IsRequired();
            entity.Property<byte[]>("RootId").HasColumnName("root_id").HasColumnType("bytea").IsRequired();
            entity.Property<byte[]>("Issuer").HasColumnName("issuer").HasColumnType("bytea").IsRequired();
            entity.Property<byte[]>("Subject").HasColumnName("subject").HasColumnType("bytea").IsRequired();
            entity.Property<byte[]>("AuthenticationEpoch").HasColumnName("authentication_epoch").HasColumnType("bytea").IsRequired();
            entity.Property<int>("TargetPortal").HasColumnName("target_portal").HasColumnType("integer").IsRequired();
            entity.Property<byte[]>("TargetApplication").HasColumnName("target_application").HasColumnType("bytea").IsRequired();
            entity.Property<DateTime>("SourceDeadline").HasColumnName("source_deadline").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property<DateTime>("CreatedAt").HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property<DateTime>("UpdatedAt").HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property<DateTime>("HandleDeadline").HasColumnName("handle_deadline").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property<int>("State").HasColumnName("state").HasColumnType("integer").IsRequired();
            entity.Property<long?>("TargetGeneration").HasColumnName("target_generation").HasColumnType("bigint");
            entity.Property<byte[]>("TargetBindingDigest").HasColumnName("target_binding_digest").HasColumnType("bytea");
            entity.Property<byte[]>("OperationId").HasColumnName("operation_id").HasColumnType("bytea");
            entity.Property<long?>("OperationFence").HasColumnName("operation_fence").HasColumnType("bigint");
            entity.Property<long?>("CredentialVersion").HasColumnName("credential_version").HasColumnType("bigint");
            entity.Property<byte[]>("NewBindingDigest").HasColumnName("new_binding_digest").HasColumnType("bytea");
            entity.Property<long?>("NewGeneration").HasColumnName("new_generation").HasColumnType("bigint");
            entity.Property<byte[]>("CompletionDigest").HasColumnName("completion_digest").HasColumnType("bytea");
            entity.Property<byte[]>("CompletionEnvelope").HasColumnName("completion_envelope").HasColumnType("bytea");
            entity.Property<long?>("ProtectionVersion").HasColumnName("protection_version").HasColumnType("bigint");
            entity.Property<DateTime?>("SessionDeadline").HasColumnName("session_deadline").HasColumnType("timestamp with time zone");
            entity.Property<DateTime?>("CompletionDeadline").HasColumnName("completion_deadline").HasColumnType("timestamp with time zone");
            entity.Property<DateTime?>("CompletedAt").HasColumnName("completed_at").HasColumnType("timestamp with time zone");
            entity.Property<bool>("Consumed").HasColumnName("consumed").HasColumnType("boolean").IsRequired();
            entity.HasKey("HandleDigest").HasName("pk_portal_handoffs");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalRoot", null).WithMany().HasForeignKey("RootId").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_root");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalBrowserContext", null).WithMany().HasForeignKey("ContextDigest").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_context");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalSlot", null).WithMany().HasForeignKey("ContextDigest", "SourcePortal").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_source_slot");
            entity.HasOne("Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence.PortalSlot", null).WithMany().HasForeignKey("ContextDigest", "TargetPortal").OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_portal_handoffs_target_slot");
            entity.HasIndex("ContextDigest", "SourcePortal").HasDatabaseName("ix_portal_handoffs_source_slot");
            entity.HasIndex("ContextDigest", "TargetPortal").HasDatabaseName("ix_portal_handoffs_target_slot");
            entity.HasIndex("ContextDigest").HasDatabaseName("ix_portal_handoffs_context");
            entity.HasIndex("RootId").HasDatabaseName("ix_portal_handoffs_root");
            entity.HasIndex("OperationId").HasDatabaseName("ix_portal_handoffs_operation").IsUnique();
            entity.HasIndex("CompletionDigest").HasDatabaseName("ix_portal_handoffs_completion").IsUnique();
            entity.HasIndex("ContextDigest", "SourcePortal", "SourceGeneration").HasDatabaseName("ix_portal_handoffs_source").IsUnique().HasFilter("state IN (1, 2)");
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
        });
    }
}
