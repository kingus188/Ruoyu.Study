namespace Ruoyu.Study.Student.Database;

internal static class SharedOriginalSchema
{
    internal const string Sql = """
        CREATE TABLE IF NOT EXISTS shared_original (
          image_id uuid PRIMARY KEY DEFAULT gen_random_uuid(), student_id varchar(36) NOT NULL,
          sha256 varchar(64) NOT NULL, object_key text NOT NULL UNIQUE,
          mime_type text NOT NULL, byte_length integer NOT NULL CHECK (byte_length > 0),
          UNIQUE(student_id, sha256));
        CREATE TABLE IF NOT EXISTS original_hold (
          image_id uuid NOT NULL REFERENCES shared_original(image_id),
          kind text NOT NULL CHECK (kind IN ('chat','emenda-job')), owner_id uuid NOT NULL,
          PRIMARY KEY(image_id, kind, owner_id));
        CREATE TABLE IF NOT EXISTS original_upload_hold (
          image_id uuid NOT NULL REFERENCES shared_original(image_id),
          record_id uuid NOT NULL REFERENCES image_upload_record(id) ON DELETE CASCADE,
          PRIMARY KEY(image_id, record_id));
        CREATE INDEX IF NOT EXISTS ix_original_upload_record ON original_upload_hold(record_id);
        CREATE OR REPLACE FUNCTION refresh_original_upload_hold() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
          DELETE FROM original_upload_hold h USING shared_original o WHERE h.record_id=NEW.id AND h.image_id=o.image_id
            AND (o.student_id<>NEW.student_id OR NOT EXISTS (SELECT 1 FROM jsonb_array_elements(upload_revision_paths(NEW.image_paths)) p
              WHERE p->>0=upload_revision_text(o.object_key)));
          RETURN NEW;
        END $$;
        CREATE OR REPLACE TRIGGER refresh_original_upload_hold AFTER UPDATE OF image_paths, student_id ON image_upload_record
          FOR EACH ROW EXECUTE FUNCTION refresh_original_upload_hold();
        CREATE OR REPLACE FUNCTION release_original_fingerprint() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
          DELETE FROM image_fingerprint f USING shared_original o WHERE o.image_id=OLD.image_id
            AND f.student_id=o.student_id AND f.oss_path=o.object_key AND (f.upload_record_id=OLD.record_id OR f.upload_record_id IS NULL);
          RETURN OLD;
        END $$;
        CREATE OR REPLACE TRIGGER release_original_fingerprint AFTER DELETE ON original_upload_hold
          FOR EACH ROW EXECUTE FUNCTION release_original_fingerprint();
        """;
}
