namespace Ruoyu.Study.Student.Database;

/// <summary>
/// vocab_plan / vocab_plan_change 建表 SQL（幂等）。
/// 正规 EF 迁移链（Sql = PlanSql + ChangeSql）、盖章库修复与 DatabaseInitializer
/// 双轨建表（按表拆开，外键拓扑排序保证先计划后变更）共用本 SQL。
/// Down 只删除新增的两张表；执行前按 docs/database/migrations.md 先停写备份。
/// 「每个 student_id 至多一个 Active」由部分唯一索引 IX_vocab_plan_student_id_active
/// （WHERE status = 1）兜底，应用层并发创建撞索引即 409。
/// </summary>
internal static class VocabularyPlanSchema
{
    internal const string PlanSql = """
        CREATE TABLE IF NOT EXISTS vocab_plan (
          id uuid NOT NULL,
          student_id uuid NOT NULL,
          book_id text NOT NULL,
          unit_ids text NULL,
          daily_new_words integer NOT NULL,
          controller smallint NOT NULL,
          controller_teacher_id uuid NULL,
          status smallint NOT NULL,
          start_date date NOT NULL,
          total_words integer NOT NULL,
          version integer NOT NULL,
          created_at timestamp with time zone NOT NULL,
          updated_at timestamp with time zone NOT NULL,
          CONSTRAINT PK_vocab_plan PRIMARY KEY (id),
          CONSTRAINT FK_vocab_plan_student_profile_student_id
            FOREIGN KEY (student_id) REFERENCES student_profile (id) ON DELETE CASCADE
        );
        CREATE UNIQUE INDEX IF NOT EXISTS IX_vocab_plan_student_id_active
          ON vocab_plan (student_id) WHERE status = 1;
        CREATE INDEX IF NOT EXISTS IX_vocab_plan_student_id_status_updated_at
          ON vocab_plan (student_id, status, updated_at);
        """;

    internal const string ChangeSql = """
        CREATE TABLE IF NOT EXISTS vocab_plan_change (
          id uuid NOT NULL,
          plan_id uuid NOT NULL,
          actor_type smallint NOT NULL,
          actor_teacher_id uuid NULL,
          action text NOT NULL,
          before_values text NULL,
          after_values text NULL,
          created_at timestamp with time zone NOT NULL,
          CONSTRAINT PK_vocab_plan_change PRIMARY KEY (id),
          CONSTRAINT FK_vocab_plan_change_vocab_plan_plan_id
            FOREIGN KEY (plan_id) REFERENCES vocab_plan (id) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS IX_vocab_plan_change_plan_id_created_at
          ON vocab_plan_change (plan_id, created_at);
        """;

    internal const string Sql = PlanSql + "\n" + ChangeSql;

    internal const string Down = """
        DROP TABLE IF EXISTS vocab_plan_change;
        DROP TABLE IF EXISTS vocab_plan;
        """;
}
