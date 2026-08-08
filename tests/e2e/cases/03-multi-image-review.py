#!/usr/bin/env python3
"""Case 03: three images -> one worker-generated mistake -> review.

This is retained for the real multi-image JSON/source-region contract, worker
processing and OSS migration; those effects span services and are not covered
by UTs together.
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

        record_id = client.upload_images(
            student_token,
            ["test_image.png", "test_image_1.png", "test_image_2.png"],
        )
        items = client.wait_mistakes(admin_token, record_id)
        assert len(items) == 1, f"期望后台创建 1 条多图错题，实际 {len(items)} 条"
        first_item = client.get_mistake(str(items[0]["id"]))
        assert len(first_item.get("sourceRegions", [])) == 3, "sourceRegions 未包含 3 张图片"

        client.review_item(teacher_token, str(items[0]["id"]), 2)
        client.wait_upload_deleted(student_id, record_id)

        final_item = client.get_mistake(str(items[0]["id"]))
        assert final_item.get("reviewStatus") == 2, "多图审核后的错题状态不是 Confirmed"
        assert len(final_item.get("sourceRegions", [])) == 3, "审核后的 sourceRegions 数量不是 3"
        assert all(
            str(region.get("sourceImagePath", "")).startswith("mistakes/")
            for region in final_item.get("sourceRegions", [])
        ), "多图审核后的图片路径未全部迁移到 mistakes/"
        print("PASS: 03-multi-image-review")
        return 0
    except Exception as exc:
        print(f"FAIL: 03-multi-image-review: {exc}", file=sys.stderr)
        return 1
    finally:
        client.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
