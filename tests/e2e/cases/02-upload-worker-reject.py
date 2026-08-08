#!/usr/bin/env python3
"""Case 02: user upload -> Mistake worker -> teacher rejection.

The rejection branch is retained because it exercises real OSS rollback,
MistakeItem deletion and Student returned-record creation across services.
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from lib.client import E2EClient, _status_value


def main() -> int:
    client = E2EClient()
    try:
        admin_token = client.admin_login()
        student_token, student_info = client.user_login()
        teacher_token, teacher_info = client.teacher_login()
        client.ensure_teacher_subject(admin_token, str(teacher_info["userId"]))
        student_id = client.ensure_student(str(student_info["userId"]))

        record_id = client.upload_images(student_token, ["test_image.png"])
        items = client.wait_mistakes(admin_token, record_id)
        assert len(items) == 1, f"期望后台创建 1 条错题，实际 {len(items)} 条"

        client.review_item(
            teacher_token,
            str(items[0]["id"]),
            3,
            return_reason="E2E rejection",
        )
        assert client.get_mistakes(admin_token, record_id) == [], "退回后错题仍然存在"

        uploads = client.list_uploads(student_id)
        returned = [item for item in uploads if _status_value(item.get("status")) == 5]
        assert returned, "退回后未创建 status=5 的上传记录"
        assert any(
            all(str(image.get("path", "")).startswith("uploads/") for image in item.get("imageEntries", []))
            for item in returned
        ), "退回记录中的图片路径未回到 uploads/"
        print("PASS: 02-upload-worker-reject")
        return 0
    except Exception as exc:
        print(f"FAIL: 02-upload-worker-reject: {exc}", file=sys.stderr)
        return 1
    finally:
        client.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
