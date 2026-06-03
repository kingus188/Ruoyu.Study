
import os
import sqlite3

def test_psql():
    os.environ["USE_SQLITE"] = "true"
    
    # 模拟 test_helpers 里的 psql 函数
    def psql(db, query):
        use_sqlite = os.environ.get("USE_SQLITE", "false").lower() in ("1", "true", "yes")
        if use_sqlite:
            db_path_map = {
                "ruoyu_study_student": "/Users/phil/Code/git/Ruoyu.Study/backend/ruoyu.student/src/Host/data/student.db",
                "ruoyu_study_mistake": "/Users/phil/Code/git/Ruoyu.Study/backend/ruoyu.mistake/src/Host/data/mistake.db"
            }
            db_path = db_path_map.get(db)
            if not db_path:
                return ""
            try:
                conn = sqlite3.connect(db_path)
                cursor = conn.cursor()
                cursor.execute(query)
                if query.strip().upper().startswith("SELECT"):
                    result = cursor.fetchone()
                    conn.close()
                    print(f"Raw result from DB: {result}")
                    return str(result[0]) if result else ""
                else:
                    conn.commit()
                    conn.close()
                    return str(cursor.rowcount)
            except Exception as e:
                print(f"SQLite error: {e}")
                return ""

    # 测试我们的上传记录
    upload_record_id = "efe5a64f-b7a1-4807-abe9-bff24778020a"
    query = f"SELECT status FROM image_upload_record WHERE id = '{upload_record_id}';"
    status_value = psql("ruoyu_study_student", query)
    print(f"status_value = {repr(status_value)}")
    status_int = int(status_value) if status_value else 0
    print(f"status_int = {status_int}")

if __name__ == "__main__":
    test_psql()
