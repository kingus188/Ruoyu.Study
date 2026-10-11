namespace Ruoyu.Study.Student.Database;

internal static class VocabularyFreeReviewSchema
{
    internal const string Sql = """
        ALTER TABLE vocab_issued_question ALTER COLUMN plan_id DROP NOT NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid='vocab_issued_question'::regclass
            AND conname='CK_vocab_issued_question_free_review') THEN
            ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_free_review"
              CHECK (plan_id IS NOT NULL OR kind=2);
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        LOCK TABLE vocab_issued_question IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_issued_question WHERE plan_id IS NULL) THEN
            RAISE EXCEPTION 'Free review questions prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_issued_question ALTER COLUMN plan_id SET NOT NULL;
        ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_free_review";
        """;
}
