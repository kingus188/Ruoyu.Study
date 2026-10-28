-- Explicit maintenance operation, never executed by application startup.
-- Stop writers and restore-test a complete backup before applying with psql ON_ERROR_STOP=1.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';
LOCK TABLE vocab_plan, vocab_plan_day, vocab_plan_change, vocab_issued_question,
  vocab_attempt, vocab_memory_card, vocab_review_log, vocab_plan_legacy_history IN ACCESS EXCLUSIVE MODE;

CREATE TEMP TABLE consolidation_before ON COMMIT DROP AS
SELECT
  (SELECT count(*) FROM vocab_issued_question) AS questions,
  (SELECT md5(coalesce(jsonb_agg(to_jsonb(q)-'plan_id' ORDER BY id)::text,'[]')) FROM vocab_issued_question q) AS question_facts,
  (SELECT md5(coalesce(jsonb_agg(to_jsonb(a) ORDER BY issued_question_id)::text,'[]')) FROM vocab_attempt a) AS answers,
  (SELECT md5(coalesce(jsonb_agg(to_jsonb(c) ORDER BY student_id,word_key,meaning_key)::text,'[]')) FROM vocab_memory_card c) AS cards,
  (SELECT md5(coalesce(jsonb_agg(to_jsonb(l) ORDER BY id)::text,'[]')) FROM vocab_review_log l) AS reviews;
CREATE TEMP TABLE consolidation_active_before ON COMMIT DROP AS SELECT id,to_jsonb(p) AS original FROM vocab_plan p WHERE status=1;
CREATE TEMP TABLE consolidation_dates_before ON COMMIT DROP AS
SELECT DISTINCT p.student_id,d.local_date FROM vocab_plan_day d JOIN vocab_plan p ON p.id=d.plan_id WHERE d.completed_at IS NOT NULL
UNION SELECT h.student_id,(j->>'date')::date FROM vocab_plan_legacy_history h CROSS JOIN LATERAL jsonb_array_elements(h.completed_days) j;

DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM vocab_issued_question q JOIN vocab_plan p ON p.id=q.plan_id
             WHERE p.status IN (2,3) AND q.answered_at IS NULL AND q.expires_at>now()) THEN
    RAISE EXCEPTION 'Unexpired legacy questions require a fresh maintenance review.';
  END IF;
  IF EXISTS (SELECT 1 FROM vocab_plan_day d JOIN vocab_plan p ON p.id=d.plan_id
             WHERE p.status IN (2,3) AND d.local_date >= (now() AT TIME ZONE 'Asia/Shanghai')::date) THEN
    RAISE EXCEPTION 'Current-day legacy progress requires a fresh maintenance review.';
  END IF;
END $$;

-- Only students who actually have legacy settings get a current routine.
WITH latest AS (
  SELECT DISTINCT ON (student_id) p.* FROM vocab_plan p
  WHERE status IN (2,3) AND NOT EXISTS (SELECT 1 FROM vocab_plan a WHERE a.student_id=p.student_id AND a.status=1)
  ORDER BY student_id,updated_at DESC,id DESC
)
INSERT INTO vocab_plan(id,student_id,book_id,unit_ids,segments,daily_new_words,controller,controller_teacher_id,
  status,start_date,total_words,version,created_at,updated_at)
SELECT gen_random_uuid(),student_id,book_id,unit_ids,segments,daily_new_words,controller,controller_teacher_id,
  1,(now() AT TIME ZONE 'Asia/Shanghai')::date,total_words,0,now(),now() FROM latest;

CREATE TEMP TABLE consolidation_mapping ON COMMIT DROP AS
SELECT old.id AS source_plan_id,old.student_id,current.id AS target_plan_id
FROM vocab_plan old JOIN vocab_plan current ON current.student_id=old.student_id AND current.status=1
WHERE old.status IN (2,3);

INSERT INTO vocab_plan_legacy_history(source_plan_id,student_id,target_plan_id,status,started_at,ended_at,
  completed_at,reactivated_at,completed_days)
SELECT p.id,p.student_id,m.target_plan_id,p.status,p.created_at,p.updated_at,c.completed_at,r.reactivated_at,
  coalesce((SELECT jsonb_agg(jsonb_build_object('date',to_char(d.local_date,'YYYY-MM-DD'),'completedAt',d.completed_at)
    ORDER BY d.local_date) FROM vocab_plan_day d WHERE d.plan_id=p.id AND d.completed_at IS NOT NULL),'[]'::jsonb)
FROM consolidation_mapping m JOIN vocab_plan p ON p.id=m.source_plan_id
LEFT JOIN LATERAL (SELECT max(created_at) AS reactivated_at FROM vocab_plan_change
  WHERE plan_id=p.id AND action='reactivate') r ON true
LEFT JOIN LATERAL (SELECT max(created_at) AS completed_at FROM vocab_plan_change
  WHERE plan_id=p.id AND action='complete' AND created_at<=r.reactivated_at) c ON true;

UPDATE vocab_issued_question q SET plan_id=m.target_plan_id FROM consolidation_mapping m WHERE q.plan_id=m.source_plan_id;

DO $$ DECLARE m record; BEGIN
  FOR m IN SELECT * FROM consolidation_mapping ORDER BY source_plan_id LOOP
    IF EXISTS (SELECT 1 FROM vocab_plan_day a JOIN vocab_plan_day b ON b.plan_id=m.target_plan_id AND b.local_date=a.local_date
      WHERE a.plan_id=m.source_plan_id AND
        ((a.new_words_learned>0 AND b.new_words_learned>0)
         OR (a.daily_tasks IS NOT NULL AND b.daily_tasks IS NOT NULL AND a.daily_tasks<>b.daily_tasks))) THEN
      RAISE EXCEPTION 'Conflicting historical progress requires an explicit merge decision.';
    END IF;
    UPDATE vocab_plan_day target SET
      new_words_learned=target.new_words_learned+old.new_words_learned,
      due_in_scope=(SELECT coalesce(jsonb_agg(DISTINCT value),'[]'::jsonb)::text
        FROM jsonb_array_elements(target.due_in_scope::jsonb || old.due_in_scope::jsonb)),
      reviewed_in_scope=(SELECT coalesce(jsonb_agg(DISTINCT value),'[]'::jsonb)::text
        FROM jsonb_array_elements(target.reviewed_in_scope::jsonb || old.reviewed_in_scope::jsonb)),
      completed_at=LEAST(target.completed_at,old.completed_at),
      daily_tasks=coalesce(target.daily_tasks,old.daily_tasks),version=target.version+1
    FROM vocab_plan_day old WHERE old.plan_id=m.source_plan_id AND target.plan_id=m.target_plan_id AND target.local_date=old.local_date;
    DELETE FROM vocab_plan_day old WHERE old.plan_id=m.source_plan_id
      AND EXISTS (SELECT 1 FROM vocab_plan_day target WHERE target.plan_id=m.target_plan_id AND target.local_date=old.local_date);
    UPDATE vocab_plan_day SET plan_id=m.target_plan_id WHERE plan_id=m.source_plan_id;
  END LOOP;
END $$;

-- Original question IDs, answers, memory states and first-learning origins remain intact.
DELETE FROM vocab_plan p USING consolidation_mapping m WHERE p.id=m.source_plan_id;

DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM consolidation_active_before b LEFT JOIN vocab_plan p ON p.id=b.id WHERE p.id IS NULL OR to_jsonb(p)<>b.original) THEN
    RAISE EXCEPTION 'Existing current settings changed.';
  END IF;
  IF (SELECT questions FROM consolidation_before)<>(SELECT count(*) FROM vocab_issued_question)
    OR (SELECT question_facts FROM consolidation_before)<>(SELECT md5(coalesce(jsonb_agg(to_jsonb(q)-'plan_id' ORDER BY id)::text,'[]')) FROM vocab_issued_question q)
    OR (SELECT answers FROM consolidation_before)<>(SELECT md5(coalesce(jsonb_agg(to_jsonb(a) ORDER BY issued_question_id)::text,'[]')) FROM vocab_attempt a)
    OR (SELECT cards FROM consolidation_before)<>(SELECT md5(coalesce(jsonb_agg(to_jsonb(c) ORDER BY student_id,word_key,meaning_key)::text,'[]')) FROM vocab_memory_card c)
    OR (SELECT reviews FROM consolidation_before)<>(SELECT md5(coalesce(jsonb_agg(to_jsonb(l) ORDER BY id)::text,'[]')) FROM vocab_review_log l) THEN
    RAISE EXCEPTION 'Learning facts changed during consolidation.';
  END IF;
  IF EXISTS (
    WITH after_dates AS (
      SELECT DISTINCT p.student_id,d.local_date FROM vocab_plan_day d JOIN vocab_plan p ON p.id=d.plan_id WHERE d.completed_at IS NOT NULL
      UNION SELECT h.student_id,(j->>'date')::date FROM vocab_plan_legacy_history h CROSS JOIN LATERAL jsonb_array_elements(h.completed_days) j
    )
    (SELECT * FROM consolidation_dates_before EXCEPT SELECT * FROM after_dates)
    UNION ALL (SELECT * FROM after_dates EXCEPT SELECT * FROM consolidation_dates_before)
  ) THEN RAISE EXCEPTION 'Check-in dates changed during consolidation.'; END IF;
  IF EXISTS (SELECT 1 FROM vocab_memory_card c WHERE c.first_learned_plan_id IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM vocab_plan p WHERE p.id=c.first_learned_plan_id AND p.student_id=c.student_id)
    AND NOT EXISTS (SELECT 1 FROM vocab_plan_legacy_history h WHERE h.source_plan_id=c.first_learned_plan_id AND h.student_id=c.student_id)) THEN
    RAISE EXCEPTION 'Unresolved first-learning provenance.';
  END IF;
END $$;

SELECT jsonb_build_object('mapping',coalesce((SELECT jsonb_agg(to_jsonb(m)) FROM consolidation_mapping m),'[]'::jsonb),
  'currentPlans',(SELECT count(*) FROM vocab_plan),'dayRows',(SELECT count(*) FROM vocab_plan_day),
  'questions',(SELECT count(*) FROM vocab_issued_question),'answers',(SELECT count(*) FROM vocab_attempt),
  'cards',(SELECT count(*) FROM vocab_memory_card),'reviewLogs',(SELECT count(*) FROM vocab_review_log),
  'archivedHistories',(SELECT count(*) FROM vocab_plan_legacy_history)) AS consolidation_result;
COMMIT;
