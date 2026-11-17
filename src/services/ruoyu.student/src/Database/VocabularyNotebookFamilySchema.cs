namespace Ruoyu.Study.Student.Database;

internal static class VocabularyNotebookFamilySchema
{
    internal const string Link = "(family_source_word_key IS NULL AND family_source_word IS NULL AND family_source_word_id IS NULL"
        + " AND family_relation_type IS NULL AND family_direction IS NULL AND NOT family_only)"
        + " OR (status = 1 AND family_source_word_key IS NOT NULL AND btrim(family_source_word_key) <> ''"
        + " AND family_source_word_key <> word_key AND family_source_word IS NOT NULL AND btrim(family_source_word) <> ''"
        + " AND family_source_word_id IS NOT NULL AND btrim(family_source_word_id) <> ''"
        + " AND family_relation_type IS NOT NULL AND family_relation_type IN ('derived_noun','derived_verb','derived_adjective','derived_adverb')"
        + " AND family_direction IS NOT NULL AND family_direction IN ('incoming','outgoing'))";

    internal const string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_notebook_item
          ADD COLUMN IF NOT EXISTS family_source_word_key text NULL,
          ADD COLUMN IF NOT EXISTS family_source_word text NULL,
          ADD COLUMN IF NOT EXISTS family_source_word_id text NULL,
          ADD COLUMN IF NOT EXISTS family_relation_type text NULL,
          ADD COLUMN IF NOT EXISTS family_direction text NULL,
          ADD COLUMN IF NOT EXISTS family_only boolean NOT NULL DEFAULT false;
        DO $guard$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'vocab_notebook_item'::regclass
            AND conname = 'CK_vocab_notebook_item_family') THEN
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_family" CHECK (
        """ + Link + """
            );
          END IF;
        END $guard$;
        DO $index$
        BEGIN
          IF to_regclass('vocab_notebook_family_source') IS NULL
            AND NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory"
              WHERE "MigrationId"='20261117000000_AddVocabularyNotebookSources') THEN
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_vocab_notebook_item_family_word"
              ON vocab_notebook_item (student_id, word_key) WHERE family_only;
          END IF;
        END $index$;
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_notebook_item IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_notebook_item WHERE family_source_word_id IS NOT NULL) THEN
            RAISE EXCEPTION 'Word-family notebook items prevent schema downgrade.';
          END IF;
        END $guard$;
        DROP INDEX IF EXISTS "IX_vocab_notebook_item_family_word";
        ALTER TABLE vocab_notebook_item
          DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_family",
          DROP COLUMN IF EXISTS family_source_word_key,
          DROP COLUMN IF EXISTS family_source_word,
          DROP COLUMN IF EXISTS family_source_word_id,
          DROP COLUMN IF EXISTS family_relation_type,
          DROP COLUMN IF EXISTS family_direction,
          DROP COLUMN IF EXISTS family_only;
        """;
}
