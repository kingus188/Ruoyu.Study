namespace Ruoyu.Study.Student.Database;

/// <summary>Calendar and origin facts retained when obsolete plan settings are consolidated.</summary>
internal static class VocabularyLegacyHistorySchema
{
    internal const string Sql = """
        CREATE TABLE IF NOT EXISTS vocab_plan_legacy_history (
          source_plan_id uuid PRIMARY KEY,
          student_id uuid NOT NULL REFERENCES student_profile(id) ON DELETE CASCADE,
          target_plan_id uuid NOT NULL,
          status smallint NOT NULL CHECK(status IN (2,3)),
          started_at timestamptz NOT NULL, ended_at timestamptz NOT NULL,
          completed_at timestamptz NULL, reactivated_at timestamptz NULL,
          completed_days jsonb NOT NULL CHECK(jsonb_typeof(completed_days)='array'),
          migrated_at timestamptz NOT NULL DEFAULT now(),
          CHECK((completed_at IS NULL) = (reactivated_at IS NULL)));
        CREATE INDEX IF NOT EXISTS ix_vocab_legacy_history_student ON vocab_plan_legacy_history(student_id);
        """;

    internal const string Down = """
        LOCK TABLE vocab_plan_legacy_history IN ACCESS EXCLUSIVE MODE;
        DO $$ BEGIN
          IF EXISTS (SELECT 1 FROM vocab_plan_legacy_history) THEN
            RAISE EXCEPTION 'Consolidated vocabulary history prevents schema downgrade.';
          END IF;
        END $$;
        DROP TABLE vocab_plan_legacy_history;
        """;
}
