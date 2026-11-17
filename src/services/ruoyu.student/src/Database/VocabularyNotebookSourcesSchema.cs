namespace Ruoyu.Study.Student.Database;

internal static class VocabularyNotebookSourcesSchema
{
    internal const string Shape = "btrim(source_word_key) <> '' AND btrim(source_word) <> '' AND btrim(source_word_id) <> ''"
        + " AND relation_type IN (" + VocabularyLinkedReviewSchema.RelationTypes + ") AND direction IN ('incoming','outgoing')"
        + " AND btrim(target_word_id) <> '' AND btrim(target_meaning_id) <> '' AND btrim(target_book_id) <> ''"
        + " AND ((source_book_id = '' AND source_meaning_id = '') OR (btrim(source_book_id) <> ''"
        + " AND btrim(source_meaning_id) <> '' AND relation_id IS NOT NULL AND btrim(relation_id) <> ''))";

    internal static readonly string Sql = """
        SET LOCAL lock_timeout = '5s';
        ALTER TABLE vocab_notebook_item
          ADD COLUMN IF NOT EXISTS family_relation_id text NULL,
          ADD COLUMN IF NOT EXISTS family_source_meaning_id text NULL,
          ADD COLUMN IF NOT EXISTS family_source_book_id text NULL;
        DO $pair$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid='vocab_notebook_item'::regclass
            AND conname='CK_vocab_notebook_item_family_meaning_pair') THEN
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_family_meaning_pair" CHECK (
        """ + VocabularyLinkedReviewSchema.NotebookMeaningPair + """
            );
          END IF;
        END $pair$;
        CREATE TABLE IF NOT EXISTS vocab_notebook_family_source (
          id uuid CONSTRAINT "PK_vocab_notebook_family_source" PRIMARY KEY,
          notebook_item_id uuid NOT NULL CONSTRAINT "FK_vocab_notebook_family_source_item" REFERENCES vocab_notebook_item(id) ON DELETE CASCADE,
          source_word_key text NOT NULL, source_word text NOT NULL, source_word_id text NOT NULL,
          relation_type text NOT NULL, direction text NOT NULL, relation_id text NULL,
          source_meaning_id text NOT NULL, source_book_id text NOT NULL,
          target_word_id text NOT NULL, target_meaning_id text NOT NULL, target_book_id text NOT NULL,
          CONSTRAINT "CK_vocab_notebook_family_source_shape" CHECK (
        """ + Shape + """
          )
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_vocab_notebook_family_source_identity"
          ON vocab_notebook_family_source (notebook_item_id,source_word_id,relation_type,direction,
            target_book_id,target_word_id,target_meaning_id,source_book_id,source_meaning_id);
        INSERT INTO vocab_notebook_family_source
          (id,notebook_item_id,source_word_key,source_word,source_word_id,relation_type,direction,relation_id,
            source_meaning_id,source_book_id,target_word_id,target_meaning_id,target_book_id)
        SELECT gen_random_uuid(),id,family_source_word_key,family_source_word,family_source_word_id,
          family_relation_type,family_direction,family_relation_id,COALESCE(family_source_meaning_id,''),
          COALESCE(family_source_book_id,''),word_id,meaning_id,book_id
        FROM vocab_notebook_item item
        WHERE family_source_word_id IS NOT NULL
          AND NOT EXISTS (SELECT 1 FROM vocab_notebook_family_source source WHERE source.notebook_item_id=item.id)
        ON CONFLICT DO NOTHING;
        DROP INDEX IF EXISTS "IX_vocab_notebook_item_family_word";
        """;

    internal const string Down = """
        SET LOCAL lock_timeout = '5s';
        LOCK TABLE vocab_notebook_item, vocab_notebook_family_source IN ACCESS EXCLUSIVE MODE;
        DO $guard$
        BEGIN
          IF EXISTS (SELECT 1 FROM vocab_notebook_family_source) THEN
            RAISE EXCEPTION 'Notebook family sources prevent schema downgrade; retain the compatible application and schema.';
          END IF;
          IF EXISTS (SELECT 1 FROM vocab_notebook_item WHERE family_only GROUP BY student_id, word_key HAVING count(*) > 1) THEN
            RAISE EXCEPTION 'Multiple family meanings prevent schema downgrade.';
          END IF;
        END $guard$;
        CREATE UNIQUE INDEX "IX_vocab_notebook_item_family_word" ON vocab_notebook_item (student_id,word_key) WHERE family_only;
        DROP TABLE vocab_notebook_family_source;
        """;
}
