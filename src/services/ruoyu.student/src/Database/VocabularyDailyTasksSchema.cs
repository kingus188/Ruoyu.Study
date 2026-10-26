namespace Ruoyu.Study.Student.Database;

internal static class VocabularyDailyTasksSchema
{
    internal const string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_plan_day ADD COLUMN IF NOT EXISTS daily_tasks text NULL;
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_plan_day IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_plan_day WHERE daily_tasks IS NOT NULL) THEN
            RAISE EXCEPTION 'Saved daily vocabulary tasks prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_plan_day DROP COLUMN IF EXISTS daily_tasks;
        """;
}
