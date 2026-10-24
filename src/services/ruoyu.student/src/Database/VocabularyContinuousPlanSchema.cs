namespace Ruoyu.Study.Student.Database;

/// <summary>
/// ADR-0019「持续计划」的结构与一次性数据迁移。
/// Sql 幂等：新增 vocab_plan.segments 并把既有 book_id / unit_ids 原样转为单书段，新增
/// vocab_plan_day.new_words_exhausted；EF 迁移与 DatabaseInitializer 双轨共用。
/// ReactivateSql 只由 EF 迁移执行一次：学生没有 Active 计划，且最近一个已结束计划（Completed/Ended 中
/// updated_at 最大者）为 Completed 时，把它改回 Active 并写一条 reactivate 变更。
/// Down 在存在多书段计划时失败（旧二进制不能读取多书段范围），否则只删除新增列；恢复的计划保持 Active。
/// </summary>
internal static class VocabularyContinuousPlanSchema
{
    internal const string Sql = """
        ALTER TABLE vocab_plan ADD COLUMN IF NOT EXISTS segments text NULL;
        UPDATE vocab_plan
          SET segments = json_build_array(json_build_object('bookId', book_id, 'unitIds', unit_ids::json))::text
          WHERE segments IS NULL;
        ALTER TABLE vocab_plan ALTER COLUMN segments SET NOT NULL;
        ALTER TABLE vocab_plan_day ADD COLUMN IF NOT EXISTS new_words_exhausted boolean NOT NULL DEFAULT false;
        """;

    internal const string ReactivateSql = """
        WITH latest AS (
          SELECT DISTINCT ON (student_id) id, student_id, status
          FROM vocab_plan
          WHERE status <> 1
          ORDER BY student_id, updated_at DESC, id DESC
        ), target AS (
          SELECT p.*
          FROM vocab_plan p
          JOIN latest l ON l.id = p.id
          WHERE l.status = 2
            AND NOT EXISTS (SELECT 1 FROM vocab_plan a WHERE a.student_id = l.student_id AND a.status = 1)
        ), reactivated AS (
          UPDATE vocab_plan p
            SET status = 1, version = p.version + 1, updated_at = now()
            FROM target t
            WHERE p.id = t.id
            RETURNING p.id, p.updated_at
        )
        INSERT INTO vocab_plan_change (id, plan_id, actor_type, actor_teacher_id, action, before_values, after_values, created_at)
        SELECT gen_random_uuid(), t.id, 1, NULL, 'reactivate',
          json_build_object('bookId', t.book_id, 'unitIds', t.unit_ids::json, 'segments', t.segments::json,
            'dailyNewWords', t.daily_new_words,
            'controller', CASE t.controller WHEN 2 THEN 'Teacher' ELSE 'Student' END,
            'controllerTeacherId', t.controller_teacher_id, 'status', 'Completed', 'totalWords', t.total_words)::text,
          json_build_object('bookId', t.book_id, 'unitIds', t.unit_ids::json, 'segments', t.segments::json,
            'dailyNewWords', t.daily_new_words,
            'controller', CASE t.controller WHEN 2 THEN 'Teacher' ELSE 'Student' END,
            'controllerTeacherId', t.controller_teacher_id, 'status', 'Active', 'totalWords', t.total_words)::text,
          r.updated_at
        FROM target t
        JOIN reactivated r ON r.id = t.id;
        """;

    internal const string Down = """
        LOCK TABLE vocab_plan IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_plan WHERE json_array_length(segments::json) > 1) THEN
            RAISE EXCEPTION 'Multi-book vocabulary plans prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_plan DROP COLUMN IF EXISTS segments;
        ALTER TABLE vocab_plan_day DROP COLUMN IF EXISTS new_words_exhausted;
        """;
}
