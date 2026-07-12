#!/bin/bash
# init-db-tables.sh
# 创建 Homework / DocLibrary / Admin Portal 缺失的数据库表（按 FK 依赖顺序）
#
# 背景：DatabaseInitializer.EnsureSchemaIntegrityAsync 按实体任意顺序建表，
#       FK 依赖顺序错误会导致建表失败。此脚本按正确顺序手动建表。
#       详见 docs/deploy-test/03-known-issues.md 的 N3、N6。
#
# 幂等：可重复执行（使用 IF NOT EXISTS）

set -e

echo "================================================"
echo "Initializing missing database tables"
echo "Date: $(date -u '+%Y-%m-%dT%H:%M:%SZ')"
echo "================================================"

# ---------- Homework tables ----------
init_homework_tables() {
    echo ""
    echo "### Creating Homework tables (ruoyu_study_homework) ###"
    docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_homework <<'SQL'
-- Order: homework -> homework_detail -> homework_process_log -> homework_daily_submission

CREATE TABLE IF NOT EXISTS homework (
    id uuid NOT NULL,
    student_id character varying(36) NOT NULL,
    subject integer NOT NULL,
    title character varying(200) NOT NULL,
    description text,
    status integer NOT NULL DEFAULT 0,
    image_path text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    homework_type character varying(20) NOT NULL DEFAULT 'Normal',
    period_mode character varying(20),
    period_days integer,
    window_days integer,
    start_date date,
    scoring_model character varying(50),
    teacher_id character varying(36),
    CONSTRAINT PK_homework PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS homework_detail (
    id uuid NOT NULL,
    homework_id uuid NOT NULL,
    question_text text,
    answer text,
    image_path text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT PK_homework_detail PRIMARY KEY (id),
    CONSTRAINT FK_homework_detail_homework_homework_id
        FOREIGN KEY (homework_id) REFERENCES homework (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS homework_process_log (
    id uuid NOT NULL,
    homework_id uuid NOT NULL,
    action character varying(50) NOT NULL,
    operator_id character varying(36),
    remark text,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT PK_homework_process_log PRIMARY KEY (id),
    CONSTRAINT FK_homework_process_log_homework_homework_id
        FOREIGN KEY (homework_id) REFERENCES homework (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS homework_daily_submission (
    id uuid NOT NULL,
    homework_id uuid NOT NULL,
    student_id character varying(36) NOT NULL,
    sub_date date NOT NULL,
    image_path text,
    note text,
    submitted_at timestamp with time zone NOT NULL,
    CONSTRAINT PK_homework_daily_submission PRIMARY KEY (id),
    CONSTRAINT FK_homework_daily_submission_homework_homework_id
        FOREIGN KEY (homework_id) REFERENCES homework (id) ON DELETE CASCADE,
    CONSTRAINT UQ_hds_homework_student_date UNIQUE (homework_id, student_id, sub_date)
);

CREATE INDEX IF NOT EXISTS idx_hds_calendar ON homework_daily_submission (homework_id, student_id, sub_date);
SQL
    echo "Homework tables created."
}

# ---------- DocLibrary tables ----------
init_doclibrary_tables() {
    echo ""
    echo "### Creating DocLibrary tables (ruoyu_study_doclibrary) ###"
    docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_doclibrary <<'SQL'
-- Order: document_files -> document_parses -> document_parse_images ->
--        document_parse_blocks -> document_parse_imports

CREATE TABLE IF NOT EXISTS document_files (
    id uuid NOT NULL,
    file_name character varying(500) NOT NULL,
    file_path text NOT NULL,
    file_size bigint NOT NULL DEFAULT 0,
    file_type character varying(50),
    status integer NOT NULL DEFAULT 0,
    uploaded_at timestamp with time zone NOT NULL,
    processed_at timestamp with time zone,
    error_message text,
    CONSTRAINT PK_document_files PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS document_parses (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    parse_status integer NOT NULL DEFAULT 0,
    started_at timestamp with time zone,
    completed_at timestamp with time zone,
    page_count integer,
    word_count integer,
    error_message text,
    CONSTRAINT PK_document_parses PRIMARY KEY (id),
    CONSTRAINT FK_document_parses_document_files_document_id
        FOREIGN KEY (document_id) REFERENCES document_files (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS document_parse_images (
    id uuid NOT NULL,
    parse_id uuid NOT NULL,
    image_path text NOT NULL,
    page_number integer,
    width integer,
    height integer,
    CONSTRAINT PK_document_parse_images PRIMARY KEY (id),
    CONSTRAINT FK_document_parse_images_document_parses_parse_id
        FOREIGN KEY (parse_id) REFERENCES document_parses (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS document_parse_blocks (
    id uuid NOT NULL,
    parse_id uuid NOT NULL,
    block_type character varying(50) NOT NULL,
    content text NOT NULL,
    page_number integer,
    bbox text,
    confidence real,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT PK_document_parse_blocks PRIMARY KEY (id),
    CONSTRAINT FK_document_parse_blocks_document_parses_parse_id
        FOREIGN KEY (parse_id) REFERENCES document_parses (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS document_parse_imports (
    id uuid NOT NULL,
    parse_id uuid NOT NULL,
    import_source character varying(100),
    import_status integer NOT NULL DEFAULT 0,
    imported_at timestamp with time zone NOT NULL,
    CONSTRAINT PK_document_parse_imports PRIMARY KEY (id),
    CONSTRAINT FK_document_parse_imports_document_parses_parse_id
        FOREIGN KEY (parse_id) REFERENCES document_parses (id) ON DELETE CASCADE
);

-- Trigger for updated_at (if not exists)
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.triggers
        WHERE event_object_table = 'document_files' AND trigger_name = 'trg_document_files_updated_at'
    ) THEN
        CREATE OR REPLACE FUNCTION update_updated_at_column()
        RETURNS TRIGGER AS $func$
        BEGIN
            NEW.updated_at = NOW();
            RETURN NEW;
        END;
        $func$ LANGUAGE plpgsql;

        CREATE TRIGGER trg_document_files_updated_at
            BEFORE UPDATE ON document_files
            FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
    END IF;
END $$;
SQL
    echo "DocLibrary tables created."
}

# ---------- Admin Portal tables ----------
init_admin_tables() {
    echo ""
    echo "### Creating Admin Portal tables (ruoyu_admin) ###"
    docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_admin <<'SQL'
-- OssAuditRecords: DatabaseInitializer switch 缺少此 case（N3）
-- OssAuditRuns: 已由 DatabaseInitializer 自动创建，此处 IF NOT EXISTS 兜底

CREATE TABLE IF NOT EXISTS "OssAuditRecords" (
    "Id" bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "ObjectPath" text NOT NULL,
    "Bucket" text NOT NULL,
    "Size" bigint NOT NULL DEFAULT 0,
    "LastModified" bigint NOT NULL DEFAULT 0,
    "Status" integer NOT NULL DEFAULT 0,
    "CreatedAt" bigint NOT NULL DEFAULT 0,
    "ResolvedAt" bigint NULL,
    "Note" text NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_OssAuditRecords_ObjectPath"
    ON "OssAuditRecords" ("ObjectPath");
CREATE INDEX IF NOT EXISTS "IX_OssAuditRecords_Status"
    ON "OssAuditRecords" ("Status");
CREATE INDEX IF NOT EXISTS "IX_OssAuditRecords_Bucket"
    ON "OssAuditRecords" ("Bucket");
CREATE INDEX IF NOT EXISTS "IX_OssAuditRecords_CreatedAt"
    ON "OssAuditRecords" ("CreatedAt");

CREATE TABLE IF NOT EXISTS "OssAuditRuns" (
    "Id" bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "StartedAt" bigint NOT NULL,
    "CompletedAt" bigint NULL,
    "Status" integer NOT NULL DEFAULT 0,
    "NewZombieCount" integer NOT NULL DEFAULT 0,
    "TriggerType" text NOT NULL DEFAULT 'scheduled',
    "ErrorMessage" text NULL
);

CREATE INDEX IF NOT EXISTS "IX_OssAuditRuns_StartedAt"
    ON "OssAuditRuns" ("StartedAt");
SQL
    echo "Admin Portal tables created."
}

# ---------- Main ----------
init_homework_tables
init_doclibrary_tables
init_admin_tables

echo ""
echo "### Verification ###"
for db in ruoyu_study_homework ruoyu_study_doclibrary ruoyu_admin; do
    echo "--- Tables in $db ---"
    docker exec ruoyu-postgres psql -U postgres -d "$db" -c "\dt" 2>/dev/null
done

echo ""
echo "================================================"
echo "All tables initialized successfully."
echo "================================================"
