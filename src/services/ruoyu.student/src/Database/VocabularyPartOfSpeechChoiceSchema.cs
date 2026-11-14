namespace Ruoyu.Study.Student.Database;

internal static class VocabularyPartOfSpeechChoiceSchema
{
    internal const string AnswerShape = "((" + VocabularyFillLettersSchema.AnswerShape
        + ") AND anchor_word IS NULL AND part_of_speech IS NULL)"
        + " OR (direction=7 AND kind=2 AND options_snapshot IS NOT NULL AND correct_option_id IS NOT NULL"
        + " AND letter_pattern IS NULL AND answer_word IS NULL AND anchor_word IS NOT NULL AND btrim(anchor_word) <> ''"
        + " AND part_of_speech IS NOT NULL AND part_of_speech IN ('noun','verb','adjective','adverb','pronoun','preposition','conjunction','determiner','article','numeral','interjection'))";

    internal const string Sql = """
        ALTER TABLE vocab_issued_question ADD COLUMN IF NOT EXISTS anchor_word text NULL;
        ALTER TABLE vocab_issued_question ADD COLUMN IF NOT EXISTS part_of_speech text NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid='vocab_issued_question'::regclass
            AND conname='CK_vocab_issued_question_answer_shape' AND convalidated
            AND strpos(pg_get_constraintdef(oid), 'part_of_speech') > 0) THEN
            ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_answer_shape";
            ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_answer_shape" CHECK (
        """ + AnswerShape + """
            );
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        LOCK TABLE vocab_issued_question IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_issued_question WHERE direction=7) THEN
            RAISE EXCEPTION 'Part-of-speech questions prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_answer_shape";
        ALTER TABLE vocab_issued_question DROP COLUMN IF EXISTS anchor_word;
        ALTER TABLE vocab_issued_question DROP COLUMN IF EXISTS part_of_speech;
        ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_answer_shape" CHECK (
        """ + VocabularyFillLettersSchema.AnswerShape + """
        );
        """;
}
