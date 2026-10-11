namespace Ruoyu.Study.Student.Database;

/// <summary>
/// vocab_plan_day / vocab_issued_question / vocab_attempt 建表 SQL（幂等）。
/// 正规 EF 迁移链（Sql = DaySql + QuestionSql + AttemptSql）、盖章库修复与
/// DatabaseInitializer 双轨建表（按表拆开，外键拓扑排序）共用本 SQL。
/// Down 只删除新增的三张表；执行前按 docs/database/migrations.md 先停写备份。
/// 「每题至多判分一次」由 vocab_attempt 主键（= issued_question_id，一对一）兜底；
/// (plan_id, local_date) 唯一由 vocab_plan_day 复合主键兜底；三张表均随学生级联删除
/// （issued_question 直挂 student_profile，plan_day/attempt 经 plan/question 链式级联）。
/// </summary>
internal static class VocabularyDailySchema
{
    internal const string DaySql = """
        CREATE TABLE IF NOT EXISTS vocab_plan_day (
          plan_id uuid NOT NULL,
          local_date date NOT NULL,
          new_words_target integer NOT NULL,
          new_words_learned integer NOT NULL,
          due_in_scope text NOT NULL,
          reviewed_in_scope text NOT NULL,
          completed_at timestamp with time zone NULL,
          version integer NOT NULL,
          created_at timestamp with time zone NOT NULL,
          updated_at timestamp with time zone NOT NULL,
          CONSTRAINT PK_vocab_plan_day PRIMARY KEY (plan_id, local_date),
          CONSTRAINT FK_vocab_plan_day_vocab_plan_plan_id
            FOREIGN KEY (plan_id) REFERENCES vocab_plan (id) ON DELETE CASCADE
        );
        """;

    internal const string QuestionSql = """
        CREATE TABLE IF NOT EXISTS vocab_issued_question (
          id uuid NOT NULL,
          student_id uuid NOT NULL,
          plan_id uuid NOT NULL,
          kind smallint NOT NULL,
          word_key text NOT NULL,
          meaning_key text NOT NULL,
          word_id text NOT NULL,
          meaning_id text NOT NULL,
          book_id text NOT NULL,
          unit_id text NULL,
          direction smallint NOT NULL,
          prompt text NOT NULL,
          options_snapshot text NOT NULL,
          correct_option_id uuid NOT NULL,
          issued_at timestamp with time zone NOT NULL,
          expires_at timestamp with time zone NOT NULL,
          answered_at timestamp with time zone NULL,
          CONSTRAINT PK_vocab_issued_question PRIMARY KEY (id),
          CONSTRAINT FK_vocab_issued_question_student_profile_student_id
            FOREIGN KEY (student_id) REFERENCES student_profile (id) ON DELETE CASCADE,
          CONSTRAINT FK_vocab_issued_question_vocab_plan_plan_id
            FOREIGN KEY (plan_id) REFERENCES vocab_plan (id) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS IX_vocab_issued_question_student_kind_issued_at
          ON vocab_issued_question (student_id, kind, issued_at);
        CREATE INDEX IF NOT EXISTS IX_vocab_issued_question_student_word_kind
          ON vocab_issued_question (student_id, word_key, kind);
        """;

    internal const string AttemptSql = """
        CREATE TABLE IF NOT EXISTS vocab_attempt (
          issued_question_id uuid NOT NULL,
          result smallint NOT NULL,
          selected_option_id uuid NULL,
          elapsed_ms integer NOT NULL,
          rating smallint NOT NULL,
          answered_at timestamp with time zone NOT NULL,
          local_date date NOT NULL,
          CONSTRAINT PK_vocab_attempt PRIMARY KEY (issued_question_id),
          CONSTRAINT FK_vocab_attempt_vocab_issued_question_issued_question_id
            FOREIGN KEY (issued_question_id) REFERENCES vocab_issued_question (id) ON DELETE CASCADE
        );
        """;

    internal const string Sql = DaySql + "\n" + QuestionSql + "\n" + AttemptSql;

    internal const string Down = """
        DROP TABLE IF EXISTS vocab_attempt;
        DROP TABLE IF EXISTS vocab_issued_question;
        DROP TABLE IF EXISTS vocab_plan_day;
        """;
}
