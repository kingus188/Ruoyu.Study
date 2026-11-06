#!/usr/bin/env python3
"""Case 04: account without a student -> the User Portal console binds it -> User Portal sees it (ADR-0030)."""

import sys
import uuid
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from lib.client import E2EClient, _unwrap
from lib.admin_session import AdminError


def main() -> int:
    client = E2EClient()
    try:
        client.admin_connect()
        initial = client.portal_login_response(
            client.user_url, client.student_phone, "student"
        )
        user_id = str(initial["userInfo"]["userId"])
        assert initial.get("hasStudent") is False, "test account already has a student"
        assert initial.get("students") == [], "unbound account returned students"

        created = client.call(
            "POST",
            client.admin_url,
            "/api/console/students",
            payload={
                "name": f"E2E-bound-student-{uuid.uuid4().hex[:8]}",
                "grade": 3,
                "identityAccountIds": [user_id],
            },
        )
        student = _unwrap(created) or {}
        student_id = str(student.get("id", ""))
        if not student_id:
            raise AdminError("POST", "/api/console/students", 200, "unexpected_business_response")
        client.created_student_id = student_id

        accounts = client.call(
            "GET",
            client.admin_url,
            f"/api/console/students/{student_id}/accounts",
        )
        linked = (_unwrap(accounts) or {}).get("accounts") or []
        account_ids = {str(item.get("userId", "")).lower() for item in linked}
        assert user_id.lower() in account_ids, "Console-created student is not linked to the account"

        after = client.portal_login_response(
            client.user_url, client.student_phone, "student"
        )
        students = after.get("students") or []
        assert after.get("hasStudent") is True, "User Portal still reports no student"
        assert any(str(item.get("id")) == student_id for item in students), (
            "User Portal does not return the console-bound student"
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
