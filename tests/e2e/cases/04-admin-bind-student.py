#!/usr/bin/env python3
"""Case 04: account without a student -> Admin binds -> User Portal sees it."""

import sys
import uuid
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from lib.client import E2EClient, _unwrap


def main() -> int:
    client = E2EClient()
    try:
        admin_token = client.admin_login()
        initial = client.portal_login_response(
            client.user_url, client.student_phone, "student"
        )
        user_id = str(initial["userInfo"]["userId"])
        assert initial.get("hasStudent") is False, "test account already has a student"
        assert initial.get("students") == [], "unbound account returned students"

        created = client.call(
            "POST",
            client.admin_url,
            "/api/admin/students",
            token=admin_token,
            payload={
                "name": f"E2E-bound-student-{uuid.uuid4().hex[:8]}",
                "grade": 3,
                "identityAccountIds": [user_id],
            },
        )
        student = _unwrap(created) or {}
        student_id = str(student.get("id", ""))
        if not student_id:
            raise AssertionError(f"Admin create student failed: {created}")
        client.created_student_id = student_id

        accounts = client.call(
            "GET",
            client.admin_url,
            f"/api/admin/students/{student_id}/accounts",
            token=admin_token,
        )
        account_ids = _unwrap(accounts) or []
        assert user_id in account_ids, "Admin-created student is not linked to the account"

        after = client.portal_login_response(
            client.user_url, client.student_phone, "student"
        )
        students = after.get("students") or []
        assert after.get("hasStudent") is True, "User Portal still reports no student"
        assert any(str(item.get("id")) == student_id for item in students), (
            "User Portal does not return the Admin-bound student"
        )

        print("PASS: 04-admin-bind-student")
        return 0
    except Exception as exc:
        print(f"FAIL: 04-admin-bind-student: {exc}", file=sys.stderr)
        return 1
    finally:
        client.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
