using Lexarbor.Learning.Database;
using Lexarbor.Learning.Domain.Services;
using Npgsql;

namespace RosterBenchmark;

internal sealed class FixtureBook : IVocabularyScopeEntryReader
{
    public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(string bookId, IReadOnlyList<string>? units, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<VocabularyScopeEntry>>(Enumerable.Range(1, 80)
            .Select(n => new VocabularyScopeEntry($"w{n}", $"word{n}", $"m{n}", "meaning", "unit")).ToArray());
}

internal static class Seed
{
    internal static async Task<Guid> CreateAsync(string connection, LearningStorage storage, Guid[] students, Guid teacher)
    {
        await storage.EnsureAsync("roster-benchmark", default);
        await using var db = storage.OpenGate("roster-benchmark");
        await db.OpenAsync();
        await using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO learner_identity(id) SELECT unnest(@ids);
            INSERT INTO vocab_plan(id,student_id,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at,segments)
            SELECT gen_random_uuid(),id,10,1,1,'2026-11-01',80,1,'2026-11-01','2026-11-02','[{"bookId":"fixture","unitIds":null}]'
            FROM unnest(@ids) WITH ORDINALITY r(id,n) WHERE n % 5 <> 0;
            INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,completed_at,version,created_at,updated_at)
            SELECT id,'2026-11-27',10,10,'[]','[]','2026-11-27',1,'2026-11-27','2026-11-27' FROM vocab_plan;
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,due_at,reps,lapses,last_reviewed_at,first_learned_at,version)
            SELECT id,'word'||w,'meaning',2, w % 32, CASE WHEN w%2=0 THEN '2026-11-18'::timestamptz ELSE '2026-12-18'::timestamptz END,
                   2,0,'2026-11-18','2026-11-05',1 FROM unnest(@ids) WITH ORDINALITY r(id,n),generate_series(1,60) w WHERE w<=30+n;
            INSERT INTO vocab_review_log(student_id,word_key,meaning_key,rating,reviewed_at,stability_after,difficulty_after,due_after,elapsed_days,state_before,state_after)
            SELECT id,'word1','meaning',1,'2026-11-25'::timestamptz+i*interval '1 hour',1,1,'2026-11-26',1,2,3
            FROM unnest(@ids) id, generate_series(1,2) i;
            INSERT INTO vocab_issued_question(id,student_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,
                direction,prompt,letter_pattern,answer_word,issued_at,expires_at,answered_at)
            SELECT gen_random_uuid(),id,2,'word2','meaning','w2','m2','fixture',3,'wo_d2','wo_d2','word2',
                '2026-11-25'::timestamptz+i*interval '1 hour','2026-11-26','2026-11-25'::timestamptz+i*interval '1 hour'
            FROM unnest(@ids) id,generate_series(1,3) i;
            INSERT INTO vocab_attempt(issued_question_id,result,elapsed_ms,rating,answered_at,local_date)
            SELECT id,2,500,1,answered_at,'2026-11-25' FROM vocab_issued_question;
            INSERT INTO vocab_plan_legacy_history(source_plan_id,student_id,target_plan_id,status,started_at,ended_at,completed_days)
            SELECT gen_random_uuid(),student_id,id,2,'2026-10-01','2026-10-30','[{"date":"2026-10-15"}]' FROM vocab_plan;
            SELECT store_id FROM learning_schema_version;
            """;
        command.Parameters.AddWithValue("ids", students);
        var store = (Guid)(await command.ExecuteScalarAsync())!;
        await using var student = new NpgsqlConnection(connection);
        await student.OpenAsync();
        await using var routing = student.CreateCommand();
        routing.CommandText = """
            CREATE TABLE teacher_accounts(id integer PRIMARY KEY,user_id text UNIQUE);
            CREATE TABLE teacher_subjects(teacher_id integer,subject integer);
            INSERT INTO teacher_accounts VALUES(1,@teacher);
            INSERT INTO teacher_subjects VALUES(1,3);
            CREATE TABLE student_profile(id uuid PRIMARY KEY);
            CREATE TABLE learning_student_route(student_id uuid PRIMARY KEY,remote boolean,provision boolean);
            CREATE TABLE learning_destination(store_id uuid,generation uuid,enroll_new boolean,pending_student uuid,pending_operation uuid);
            CREATE TABLE learning_delete_outbox(student_id uuid);
            INSERT INTO student_profile SELECT unnest(@ids);
            INSERT INTO learning_student_route SELECT unnest(@ids),true,false;
            INSERT INTO learning_destination VALUES(@store,NULL,true,NULL,NULL);
            """;
        routing.Parameters.AddWithValue("teacher", teacher.ToString());
        routing.Parameters.AddWithValue("ids", students);
        routing.Parameters.AddWithValue("store", store);
        await routing.ExecuteNonQueryAsync();
        return store;
    }
}
