namespace Ruoyu.Study.Student.Database;

/// <summary>
/// Revised notebook items (ADR-0027): a ready item whose submission was approved with changed text keeps the text that
/// was entered in the new nullable original_word, original_part_of_speech and original_meaning columns, and the review
/// note in review_comment. Sql is idempotent and shared by the EF migration and DatabaseInitializer startup
/// convergence, where it runs after VocabularyNotebookRejectionSchema.Sql: it adds missing columns, adds the original
/// check when it is missing, and replaces a review_comment check that does not yet allow the note on a revised item
/// (for example the one the rejection SQL has just restored on a repaired table). Down refuses while any original text,
/// or a review comment on an item that is not rejected, exists (an older binary would show the revised item as an
/// ordinary one and its check would reject the note); otherwise it restores the previous review_comment check and drops
/// the columns.
/// </summary>
internal static class VocabularyNotebookRevisionSchema
{
    internal const string Original = "(original_word IS NULL AND original_part_of_speech IS NULL AND original_meaning IS NULL) OR (status = 1 AND original_word IS NOT NULL AND original_meaning IS NOT NULL)";

    internal const string ReviewComment = "review_comment IS NULL OR status = 3 OR (status = 1 AND original_word IS NOT NULL)";

    internal const string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_notebook_item ADD COLUMN IF NOT EXISTS original_word text NULL;
        ALTER TABLE vocab_notebook_item ADD COLUMN IF NOT EXISTS original_part_of_speech text NULL;
        ALTER TABLE vocab_notebook_item ADD COLUMN IF NOT EXISTS original_meaning text NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_notebook_item'::regclass
            AND conname = 'CK_vocab_notebook_item_review_comment' AND pg_get_constraintdef(oid) LIKE '%original_word%') THEN
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_review_comment";
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_review_comment" CHECK (
        """ + ReviewComment + """
            );
          END IF;
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_notebook_item'::regclass
            AND conname = 'CK_vocab_notebook_item_original') THEN
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_original" CHECK (
        """ + Original + """
            );
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_notebook_item IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_notebook_item WHERE original_word IS NOT NULL OR original_part_of_speech IS NOT NULL
            OR original_meaning IS NOT NULL OR (review_comment IS NOT NULL AND status <> 3)) THEN
            RAISE EXCEPTION 'Revised vocabulary notebook items prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_original";
        ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_review_comment";
        ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_review_comment" CHECK (
        """ + VocabularyNotebookRejectionSchema.ReviewComment + """
        );
        ALTER TABLE vocab_notebook_item DROP COLUMN IF EXISTS original_word;
        ALTER TABLE vocab_notebook_item DROP COLUMN IF EXISTS original_part_of_speech;
        ALTER TABLE vocab_notebook_item DROP COLUMN IF EXISTS original_meaning;
        """;
}
