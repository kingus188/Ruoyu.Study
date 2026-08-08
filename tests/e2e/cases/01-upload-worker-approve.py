#!/usr/bin/env python3
"""Case 01: user upload -> Mistake worker -> teacher approval.

The real upload, background processing, OSS migration and teacher review span
multiple deployed services and cannot be replaced by unit tests.
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from lib.client import E2EClient


def main() -> int:
    client = E2EClient()
    try:
        admin_token = client.admin_login()
        student_token, student_info = client.user_login()
        teacher_token, teacher_info = client.teacher_login()
        client.ensure_teacher_subject(admin_token, str(teacher_info["userId"]))
        student_id = client.ensure_student(str(student_info["userId"]))

        record_id = client.upload_images(student_token, ["test_image_1.png"])
        items = client.wait_mistakes(admin_token, record_id)
        assert len(items) == 1, f"期望后台创建 1 条错题，实际 {len(items)} 条"
        assert client.pending_reviews(teacher_token, record_id), "教师待审核列表未出现该上传记录"

        client.review_item(teacher_token, str(items[0]["id"]), 2)
        client.wait_upload_deleted(student_id, record_id)
        final_item = client.get_mistake(str(items[0]["id"]))
        assert final_item.get("reviewStatus") == 2, "审核通过后的错题状态不是 Confirmed"
        assert final_item.get("sourceRegions"), "审核后的错题没有 sourceRegions"
        assert all(
            str(region.get("sourceImagePath", "")).startswith("mistakes/")
            for region in final_item.get("sourceRegions", [])
        ), "审核后的图片路径未处于 mistakes/"
        print("PASS: 01-upload-worker-approve")
        return 0
    except Exception as exc:
        print(f"FAIL: 01-upload-worker-approve: {exc}", file=sys.stderr)
        return 1
    finally:
        client.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
