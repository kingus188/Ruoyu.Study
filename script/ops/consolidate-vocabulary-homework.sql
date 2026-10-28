-- Apply only alongside the reviewed Student consolidation and its verified recovery point.
BEGIN;
SET LOCAL lock_timeout = '5s';
LOCK TABLE homework,homework_detail,homework_daily_submission,homework_annotation,homework_process_log IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM homework h WHERE h.homework_type='VocabularyPlan' AND
    (EXISTS (SELECT 1 FROM homework_detail d WHERE d.homework_id=h.id)
     OR EXISTS (SELECT 1 FROM homework_daily_submission d WHERE d.homework_id=h.id)
     OR EXISTS (SELECT 1 FROM homework_annotation a WHERE a.homework_id=h.id)
     OR EXISTS (SELECT 1 FROM homework_process_log l WHERE l.homework_id=h.id))) THEN
    RAISE EXCEPTION 'Retired homework has child records; review before deletion.';
  END IF;
END $$;
DELETE FROM homework WHERE homework_type='VocabularyPlan' RETURNING id,student_id,plan_id;
COMMIT;
