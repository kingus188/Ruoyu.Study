namespace Ruoyu.Study.Student.Database;

internal static class VocabularyLinkedReviewSchema
{
    internal const string NotebookMeaningPair = """
        (family_relation_id IS NULL AND family_source_meaning_id IS NULL AND family_source_book_id IS NULL)
        OR (family_source_word_id IS NOT NULL AND family_relation_id IS NOT NULL AND btrim(family_relation_id) <> ''
            AND family_source_meaning_id IS NOT NULL AND btrim(family_source_meaning_id) <> ''
            AND family_source_book_id IS NOT NULL AND btrim(family_source_book_id) <> '')
        """;

    internal const string Inflections = "'past_tense','past_participle','ing_form','third_person_singular','plural','comparative','superlative'";
    internal const string RelationTypes = "'derived_noun','derived_verb','derived_adjective','derived_adverb'," + Inflections;
    internal static readonly string NotebookLink = VocabularyNotebookFamilySchema.Link.Replace(
        "'derived_noun','derived_verb','derived_adjective','derived_adverb'", RelationTypes, StringComparison.Ordinal);

    private const string Choice = "options_snapshot IS NOT NULL AND correct_option_id IS NOT NULL AND letter_pattern IS NULL AND answer_word IS NULL";
    private const string Spelling = "options_snapshot IS NULL AND correct_option_id IS NULL AND letter_pattern IS NOT NULL AND answer_word IS NOT NULL";
    private const string Anchor = "anchor_word IS NOT NULL AND btrim(anchor_word) <> ''";
    private const string Relation = "relation_type IS NOT NULL AND relation_type IN (" + RelationTypes + ")";
    internal const string AnswerShape = "((" + VocabularyPartOfSpeechChoiceSchema.AnswerShape + ") AND relation_type IS NULL)"
        + " OR (kind=2 AND part_of_speech IS NULL AND ((direction=4 AND " + Choice + " AND anchor_word IS NULL AND " + Relation + ")"
        + " OR (direction=5 AND " + Choice + " AND " + Anchor + " AND relation_type IS NULL)"
        + " OR (direction=6 AND " + Spelling + " AND " + Anchor + " AND " + Relation + ")))";
    internal const string FamilyHint = "(family_source_word IS NULL AND family_source_relation_type IS NULL AND family_source_direction IS NULL)"
        + " OR (direction=1 AND kind IN (1,3) AND family_source_word IS NOT NULL AND btrim(family_source_word) <> ''"
        + " AND family_source_relation_type IS NOT NULL AND family_source_relation_type IN (" + RelationTypes + ")"
        + " AND family_source_direction IS NOT NULL AND family_source_direction IN ('incoming','outgoing'))";

    internal static readonly string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_issued_question
          ADD COLUMN IF NOT EXISTS relation_type text NULL,
          ADD COLUMN IF NOT EXISTS family_source_word text NULL,
          ADD COLUMN IF NOT EXISTS family_source_relation_type text NULL,
          ADD COLUMN IF NOT EXISTS family_source_direction text NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_issued_question'::regclass
            AND conname = 'CK_vocab_issued_question_answer_shape' AND convalidated
            AND strpos(pg_get_constraintdef(oid), 'relation_type') > 0) THEN
            ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_answer_shape";
            ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_answer_shape" CHECK (
        """ + AnswerShape + """
            );
          END IF;
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_issued_question'::regclass
            AND conname = 'CK_vocab_issued_question_family_hint' AND convalidated) THEN
            ALTER TABLE vocab_issued_question DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_family_hint";
            ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_family_hint" CHECK (
        """ + FamilyHint + """
            );
          END IF;
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_notebook_item'::regclass
            AND conname = 'CK_vocab_notebook_item_family' AND convalidated
            AND strpos(pg_get_constraintdef(oid), 'past_tense') > 0) THEN
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_family";
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_family" CHECK (
        """ + NotebookLink + """
            );
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_issued_question, vocab_notebook_item IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_issued_question WHERE direction IN (4,5,6) OR family_source_word IS NOT NULL)
            OR EXISTS (SELECT 1 FROM vocab_notebook_item WHERE family_relation_type IN (
        """ + Inflections + """
            )) THEN
            RAISE EXCEPTION 'Linked vocabulary review data prevents schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_issued_question
          DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_answer_shape",
          DROP CONSTRAINT IF EXISTS "CK_vocab_issued_question_family_hint",
          DROP COLUMN IF EXISTS relation_type,
          DROP COLUMN IF EXISTS family_source_word,
          DROP COLUMN IF EXISTS family_source_relation_type,
          DROP COLUMN IF EXISTS family_source_direction;
        ALTER TABLE vocab_issued_question ADD CONSTRAINT "CK_vocab_issued_question_answer_shape" CHECK (
        """ + VocabularyPartOfSpeechChoiceSchema.AnswerShape + """
        );
        ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_family";
        ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_family" CHECK (
        """ + VocabularyNotebookFamilySchema.Link + """
        );
        """;
}
