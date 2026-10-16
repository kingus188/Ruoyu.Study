namespace Ruoyu.Study.Student.Database;

internal static class VocabularyFillLettersSchema
{
    internal const string AnswerShape = "(direction IN (1,2) AND options_snapshot IS NOT NULL AND correct_option_id IS NOT NULL AND letter_pattern IS NULL AND answer_word IS NULL) OR (direction=3 AND options_snapshot IS NULL AND correct_option_id IS NULL AND letter_pattern IS NOT NULL AND answer_word IS NOT NULL)";

    internal const string Sql = """
        ALTER TABLE vocab_issued_question ADD COLUMN IF NOT EXISTS letter_pattern text NULL;
        ALTER TABLE vocab_issued_question ADD COLUMN IF NOT EXISTS answer_word text NULL;
        ALTER TABLE vocab_issued_question ALTER COLUMN options_snapshot DROP NOT NULL;
        ALTER TABLE vocab_issued_question ALTER COLUMN correct_option_id DROP NOT NULL;
        ALTER TABLE vocab_attempt ADD COLUMN IF NOT EXISTS filled_letters text NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid='vocab_issued_question'::regclass
            AND conname='CK_vocab_issued_question_answer_shape') THEN
            ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_answer_shape"
              CHECK (
        """ + AnswerShape + """
              );
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        LOCK TABLE vocab_issued_question IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_issued_question WHERE direction=3) THEN
            RAISE EXCEPTION 'Fill-letter questions prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_answer_shape";
        ALTER TABLE vocab_issued_question ALTER COLUMN options_snapshot SET NOT NULL;
        ALTER TABLE vocab_issued_question ALTER COLUMN correct_option_id SET NOT NULL;
        ALTER TABLE vocab_issued_question DROP COLUMN IF EXISTS letter_pattern;
        ALTER TABLE vocab_issued_question DROP COLUMN IF EXISTS answer_word;
        ALTER TABLE vocab_attempt DROP COLUMN IF EXISTS filled_letters;
        """;
}
