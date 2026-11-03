namespace Ruoyu.Study.Student.Database;

/// <summary>
/// ADR-0027 学生生词本：vocab_notebook_item 建表 SQL（幂等）。EF 迁移、盖章库补表与
/// DatabaseInitializer 双轨共用。条目与记忆卡同键 (student_id, word_key, meaning_key)，
/// Ready 必须有 Lexarbor 定位、Pending 必须有投稿 ID（CHECK 兜底）。
/// Down 只删除本表（丢失全部生词本条目，不影响记忆卡与学习记录）。
/// This is the table as AddVocabularyNotebook created it; VocabularyNotebookRejectionSchema then adds review_comment
/// and the rejected status, and VocabularyNotebookRevisionSchema adds the revised mark, both in the later migrations and
/// in startup convergence after this table is created.
/// </summary>
internal static class VocabularyNotebookSchema
{
    internal const string Sql = """
        CREATE TABLE IF NOT EXISTS vocab_notebook_item (
          id uuid NOT NULL,
          student_id uuid NOT NULL,
          word_key text NOT NULL,
          meaning_key text NOT NULL,
          word text NOT NULL,
          part_of_speech text NULL,
          meaning text NOT NULL,
          status smallint NOT NULL,
          book_id text NULL,
          word_id text NULL,
          meaning_id text NULL,
          submission_id text NULL,
          added_by smallint NOT NULL,
          added_by_teacher_id uuid NULL,
          added_at timestamp with time zone NOT NULL,
          updated_at timestamp with time zone NOT NULL,
          CONSTRAINT "PK_vocab_notebook_item" PRIMARY KEY (id),
          CONSTRAINT "FK_vocab_notebook_item_student_profile_student_id"
            FOREIGN KEY (student_id) REFERENCES student_profile (id) ON DELETE CASCADE,
          CONSTRAINT "CK_vocab_notebook_item_location" CHECK (
            (status = 1 AND book_id IS NOT NULL AND word_id IS NOT NULL AND meaning_id IS NOT NULL AND submission_id IS NULL)
            OR (status = 2 AND submission_id IS NOT NULL AND book_id IS NULL AND word_id IS NULL AND meaning_id IS NULL)),
          CONSTRAINT "CK_vocab_notebook_item_added_by" CHECK (
            (added_by = 1 AND added_by_teacher_id IS NULL) OR (added_by = 2 AND added_by_teacher_id IS NOT NULL))
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_vocab_notebook_item_student_id_word_key_meaning_key"
          ON vocab_notebook_item (student_id, word_key, meaning_key);
        CREATE INDEX IF NOT EXISTS "IX_vocab_notebook_item_student_id_added_at"
          ON vocab_notebook_item (student_id, added_at);
        """;

    internal const string Down = "DROP TABLE IF EXISTS vocab_notebook_item;";
}
