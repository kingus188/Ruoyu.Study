namespace Ruoyu.Study.Student.Database;

/// <summary>
/// ADR-0026: Active vocabulary settings must name at least one book. Sql ends every Active setting whose
/// scope is empty (segments [] and no legacy book id), bumps its version and writes an `end` change with
/// actor_type=1 and before/after snapshots. History, cards, attempts and check-ins are kept; the calendar
/// interval of the ended row stops at updated_at. Idempotent: the EF migration runs it once and
/// DatabaseInitializer re-runs it on startup so settings recreated by a rolled-back binary converge again.
/// Down is a no-op because ended rows cannot be told apart from deliberate ends.
/// </summary>
internal static class VocabularyReviewOnlyRetirementSchema
{
    internal const string Sql = """
        WITH target AS (
          SELECT p.*
          FROM vocab_plan p
          WHERE p.status = 1
            AND btrim(p.book_id) = ''
            AND p.segments::jsonb = '[]'::jsonb
        ), ended AS (
          UPDATE vocab_plan p
            SET status = 3, version = p.version + 1, updated_at = now()
            FROM target t
            WHERE p.id = t.id AND p.status = 1
            RETURNING p.id, p.updated_at
        )
        INSERT INTO vocab_plan_change (id, plan_id, actor_type, actor_teacher_id, action, before_values, after_values, created_at)
        SELECT gen_random_uuid(), t.id, 1, NULL, 'end',
          json_build_object('bookId', t.book_id, 'unitIds', t.unit_ids::json, 'segments', t.segments::json,
            'dailyNewWords', t.daily_new_words,
            'controller', CASE t.controller WHEN 2 THEN 'Teacher' ELSE 'Student' END,
            'controllerTeacherId', t.controller_teacher_id, 'status', 'Active', 'totalWords', t.total_words)::text,
          json_build_object('bookId', t.book_id, 'unitIds', t.unit_ids::json, 'segments', t.segments::json,
            'dailyNewWords', t.daily_new_words,
            'controller', CASE t.controller WHEN 2 THEN 'Teacher' ELSE 'Student' END,
            'controllerTeacherId', t.controller_teacher_id, 'status', 'Ended', 'totalWords', t.total_words)::text,
          e.updated_at
        FROM target t
        JOIN ended e ON e.id = t.id;
        """;

    internal const string Down = "SELECT 1;";
}
