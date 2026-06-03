#!/usr/bin/env python3
"""
E2E test 03: 多图错题审核 + 上传记录自动清理

业务场景：
- 学生一次上传 3 张图片，3 张图拼成同一道错题（属于同一题目）
- 管理员按图片粒度分配：把 [0, 1, 2] 作为 1 个 assignment 提交 → 创建 1 条 mistake_item 包含 3 张图
- 教师审核通过 → 图片从 uploads/ 迁移到 mistakes/
- 学生端 image_paths 移除 → 上传记录被自动删除
"""
import sys
import time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))

from lib.test_helpers import (
    t, BASE_URL, SERVICES, ADMIN_API_KEY, ADMIN_USERNAME, ADMIN_PASSWORD,
    USER_TEL, USER_PASSWORD, TEACHER_USERNAME, TEACHER_PASSWORD,
    TEACHER_PHONE, STUDENT_PHONE,
    psql_student, psql_mistake, psql_minio,
    login_admin, login_user, login_teacher, register_teacher,
    upload_staging_image, get_presigned_url,
    submit_images, curl
)


def main() -> int:
    print("\n========================================")
    print("E2E 03: 多图错题审核 + 上传记录自动清理")
    print("========================================\n")

    if not login_admin():
        t.fail("管理员登录")
        return 1

    if not login_user():
        t.fail("学生登录")
        return 1

    if not login_teacher():
        print("WARN: 教师登录失败，部分步骤会跳过")
    else:
        t.ok("教师登录")

    # Step 0: 确保教师已注册为多学科教师 (语文 1 + 英语 3)
    print("\n--- Step 0: 注册多学科教师 ---")
    from lib.test_helpers import get_user_by_phone, admin_login
    admin_headers = admin_login()
    teacher_user = get_user_by_phone(admin_headers, TEACHER_PHONE)
    if teacher_user:
        register_teacher(teacher_user['userId'],
                         phone=TEACHER_PHONE,
                         subjects=[1, 3, 4],
                         username="测试教师")
        print("  ✅ 教师已配置多学科 [1, 3, 4]")
    else:
        print("WARN: 未找到教师用户，跳过注册")

    # Step 1: 学生上传 3 张图片到 staging
    print("\n--- Step 1: 上传 3 张图片到 staging ---")
    presigned_list = [get_presigned_url() for _ in range(3)]
    image_paths_staging = []
    fixtures_03 = ["test_image.png", "test_image_1.png", "test_image_2.png"]
    for i in range(3):
        img_path = upload_staging_image(presigned_list[i], f"e2e03-img-{i}", fixture=fixtures_03[i])
        image_paths_staging.append(img_path)
    t.check("上传 3 张 staging 图片", len(image_paths_staging), 3)

    # Step 2: 提交上传 → 创建 image_upload_record
    print("\n--- Step 2: 提交上传 (CreateImageUpload) ---")
    from lib.test_helpers import get_or_create_student, get_user_by_phone, admin_login
    admin_headers = admin_login()
    student_user = get_user_by_phone(admin_headers, STUDENT_PHONE)
    student_id = get_or_create_student(student_user['userId'])
    upload_resp = submit_images(student_id, image_paths_staging)
    upload_record_id = upload_resp.get("uploadRecordId")
    t.check("uploadRecordId 非空", bool(upload_record_id), True)
    if not upload_record_id:
        print(f"FAIL: 没有获取到 uploadRecordId，终止测试，响应: {upload_resp}")
        return 1

    # Step 3: 等待后台 Worker 处理 record
    print("\n--- Step 3: 等待 Worker 处理 (Pending -> Completed) ---")
    deadline = time.time() + 30
    status_value = 1
    while time.time() < deadline:
        status_value = psql_student(
            f"SELECT status FROM image_upload_record WHERE id = '{upload_record_id}';"
        )
        status_int = int(status_value) if status_value else 0
        if status_int in (3, 4):
            break
        time.sleep(1)
    t.check("record 状态进入 Completed(=3) 或 Failed(=4)", status_int in (3, 4), True)

    # Step 4: 验证 image_paths 包含 3 张图片
    print("\n--- Step 4: 验证 image_paths 包含 3 张图 ---")
    image_paths_raw = psql_student(
        f"SELECT image_paths FROM image_upload_record WHERE id = '{upload_record_id}';"
    )
    image_paths_list = image_paths_raw if isinstance(image_paths_raw, list) else []
    t.check("image_paths 元素数量", len(image_paths_list), 3)

    # Step 5: 管理员按图片粒度分配 - 3 张图作为 1 个 assignment
    print("\n--- Step 5: 管理员按图片粒度分配 (1 assignment, 3 images) ---")
    assign_resp = curl("POST",
        f"{SERVICES['admin_portal']}/api/admin/oss-upload-records/{upload_record_id}/assign",
        headers={"Content-Type": "application/json", "X-Admin-API-Key": ADMIN_API_KEY},
        data={
            "studentId": student_id,
            "assignments": [
                {
                    "subject": 1,
                    "grade": 7,
                    "imageIndices": [0, 1, 2],
                    "comments": "3 张图拼成同一道语文错题"
                }
            ]
        }
    )
    t.check("分配接口返回成功", assign_resp.get("success"), True)
    created_items = assign_resp.get("createdItems", [])
    t.check("createdItems 数量 (1 assignment → 1 item)", len(created_items), 1)
    if created_items:
        t.check("item 包含 3 张图", created_items[0].get("imageCount"), 3)
    t.check("remainingImageCount", assign_resp.get("remainingImageCount"), 0)

    mistake_item_id = created_items[0]["itemId"] if created_items else None

    # Step 6: 验证 mistake_item 表中有 1 条记录
    print("\n--- Step 6: 验证 mistake_item 数量 === 1 ---")
    mistake_count = psql_mistake(
        f"SELECT COUNT(*) FROM mistake_item WHERE source_upload_id = '{upload_record_id}';"
    )
    t.check("mistake_item 数量", int(mistake_count) if mistake_count else 0, 1)

    # Step 7: 验证 item 包含 3 张 source_regions
    print("\n--- Step 7: 验证 mistake_item.source_regions 包含 3 张图 ---")
    regions_raw = psql_mistake(
        f"SELECT source_regions FROM mistake_item WHERE id = '{mistake_item_id}';"
    )
    regions_list = regions_raw if isinstance(regions_raw, list) else []
    t.check("source_regions 元素数量", len(regions_list), 3)

    # Step 8: 教师拉取待审核列表
    print("\n--- Step 8: 教师拉取待审核列表 ---")
    pending = curl("GET",
        f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews",
        token=login_teacher()
    )
    pending_items = pending.get("data", [])
    found = any(item.get("sourceUploadId") == upload_record_id for item in pending_items)
    t.check("教师待审核列表包含该 item", found, True)

    # Step 9: 教师审核通过
    print("\n--- Step 9: 教师审核通过 ---")
    review_resp = curl("POST",
        f"{SERVICES['teacher_portal']}/api/mistake/review-item",
        headers={"Content-Type": "application/json",
                 "Authorization": f"Bearer {login_teacher()}"},
        data={"id": mistake_item_id, "reviewStatus": 2, "reviewComment": "三张图属于同一道错题，审核通过"}
    )
    t.check("审核接口成功", review_resp.get("success") is not False, True)

    # Step 10: 教师完成整批审核
    print("\n--- Step 10: 教师完成整批审核 (CompleteUploadReview) ---")
    complete_resp = curl("POST",
        f"{SERVICES['teacher_portal']}/api/mistake/complete-review",
        headers={"Content-Type": "application/json",
                 "Authorization": f"Bearer {login_teacher()}"},
        data={"sourceUploadId": upload_record_id}
    )
    t.check("整批审核成功", complete_resp.get("success") is not False, True)

    # Step 11: 等待 Student 服务从 image_paths 移除图片 + 整条记录删除
    print("\n--- Step 11: 等待 Student 服务从 image_paths 移除图片 ---")
    time.sleep(2)

    # Step 12: 验证 uploads/ 前缀文件已被迁移
    print("\n--- Step 12: 验证图片已从 uploads/ 迁移到 mistakes/ ---")
    item_after = psql_mistake(
        f"SELECT source_regions FROM mistake_item WHERE id = '{mistake_item_id}';"
    )
    regions_after = item_after if isinstance(item_after, list) else []
    all_migrated = all(
        isinstance(r, dict) and str(r.get("sourceImagePath", "")).startswith("mistakes/")
        for r in regions_after
    )
    t.check("所有图片路径已迁移到 mistakes/", all_migrated, True)

    # Step 13: 验证 image_upload_record 已被自动删除
    print("\n--- Step 13: 验证 image_upload_record 已被自动删除 ---")
    record_exists = psql_student(
        f"SELECT COUNT(*) FROM image_upload_record WHERE id = '{upload_record_id}';"
    )
    t.check("image_upload_record 已被自动删除", int(record_exists) if record_exists else 0, 0)

    # Step 14: 验证 image_fingerprint 已被级联删除
    print("\n--- Step 14: 验证 image_fingerprint 已被级联删除 ---")
    fp_count = psql_student(
        f"SELECT COUNT(*) FROM image_fingerprint WHERE upload_record_id = '{upload_record_id}';"
    )
    t.check("image_fingerprint 已被级联删除", int(fp_count) if fp_count else 0, 0)

    # Step 15: 验证 mistake_item 表 source_regions 仍保留（已迁移到 mistakes/）
    print("\n--- Step 15: 验证 mistake_item 仍保留 (1 条) ---")
    final_mistake_count = psql_mistake(
        f"SELECT COUNT(*) FROM mistake_item WHERE source_upload_id = '{upload_record_id}';"
    )
    t.check("mistake_item 最终数量", int(final_mistake_count) if final_mistake_count else 0, 1)

    print("\n========================================")
    passed = sum(1 for r in t.results if r["ok"])
    total = len(t.results)
    print(f"  E2E 03 结果: {passed}/{total} 通过")
    print("========================================\n")
    return 0 if passed == total else 1


if __name__ == "__main__":
    sys.exit(main())
