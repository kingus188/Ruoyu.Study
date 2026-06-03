
#!/usr/bin/env python3
import sys
import os

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '.testcode/e2e'))
from lib.test_helpers import *

print("Testing Teacher Portal...")

print("Step 1: Teacher login...")
teacher_token = sms_login(SERVICES['teacher_portal'], TEACHER_PHONE)
print(f"Token: {teacher_token}")

print("\nStep 2: Get pending reviews...")
pending = get_pending_reviews(teacher_token)
print(f"Response: {pending}")

print("\nStep 3: Check Teacher Portal DB for teacher subjects...")
import sqlite3
teacher_db_path = "/Users/phil/Code/git/Ruoyu.Study/teacher_portal/backend/data/teacher.db"
if os.path.exists(teacher_db_path):
    try:
        conn = sqlite3.connect(teacher_db_path)
        cursor = conn.cursor()
        cursor.execute("SELECT * FROM teacher_account;")
        print("Teacher accounts:")
        for row in cursor.fetchall():
            print(row)
        cursor.execute("SELECT * FROM teacher_subject;")
        print("\nTeacher subjects:")
        for row in cursor.fetchall():
            print(row)
        conn.close()
    except Exception as e:
        print(f"Error: {e}", file=sys.stderr)
else:
    print(f"DB not found at {teacher_db_path}")

print("\nStep 4: Check Mistake DB for mistake items...")
mistake_db_path = "/Users/phil/Code/git/Ruoyu.Study/backend/ruoyu.mistake/src/Host/data/mistake.db"
if os.path.exists(mistake_db_path):
    try:
        conn = sqlite3.connect(mistake_db_path)
        cursor = conn.cursor()
        cursor.execute("SELECT id, source_upload_id, student_id, subject, review_status FROM mistake_item;")
        print("Mistake items:")
        for row in cursor.fetchall():
            print(row)
        conn.close()
    except Exception as e:
        print(f"Error: {e}", file=sys.stderr)
else:
    print(f"DB not found at {mistake_db_path}")
