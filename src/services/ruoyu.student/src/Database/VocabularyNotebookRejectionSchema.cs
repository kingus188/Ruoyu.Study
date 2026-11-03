namespace Ruoyu.Study.Student.Database;

/// <summary>
/// Rejected notebook items (ADR-0027): status 3 keeps the rejected submission ID and Lexarbor's reason in the new
/// nullable review_comment column. Sql is idempotent and shared by the EF migration and DatabaseInitializer startup
/// convergence; the review_comment check marks an upgraded table, and its absence makes Sql replace the location check.
/// Down refuses while any rejected item or review comment exists (an older binary would read them as ready items
/// without a location); otherwise it drops the column and restores the previous location check.
/// </summary>
internal static class VocabularyNotebookRejectionSchema
{
    internal const string Location = "(status = 1 AND book_id IS NOT NULL AND word_id IS NOT NULL AND meaning_id IS NOT NULL AND submission_id IS NULL) OR (status IN (2, 3) AND submission_id IS NOT NULL AND book_id IS NULL AND word_id IS NULL AND meaning_id IS NULL)";

    internal const string ReviewComment = "review_comment IS NULL OR status = 3";

    internal const string PreviousLocation = "(status = 1 AND book_id IS NOT NULL AND word_id IS NOT NULL AND meaning_id IS NOT NULL AND submission_id IS NULL) OR (status = 2 AND submission_id IS NOT NULL AND book_id IS NULL AND word_id IS NULL AND meaning_id IS NULL)";

    internal const string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_notebook_item ADD COLUMN IF NOT EXISTS review_comment text NULL;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_notebook_item'::regclass
            AND conname = 'CK_vocab_notebook_item_review_comment') THEN
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_location";
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_location" CHECK (
        """ + Location + """
            );
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_review_comment" CHECK (
        """ + ReviewComment + """
            );
          END IF;
        END $guard$;
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_notebook_item IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_notebook_item WHERE status = 3 OR review_comment IS NOT NULL) THEN
            RAISE EXCEPTION 'Rejected vocabulary notebook items prevent schema downgrade.';
          END IF;
        END $guard$;
        ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_review_comment";
        ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_location";
        ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_location" CHECK (
        """ + PreviousLocation + """
        );
        ALTER TABLE vocab_notebook_item DROP COLUMN IF EXISTS review_comment;
        """;
}
