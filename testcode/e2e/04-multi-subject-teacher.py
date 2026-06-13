#!/usr/bin/env python3
"""
E2E test 04: 多学科教师筛选 + 跨学科分配

业务场景：
- 学生上传 3 条记录（每条 1 张图）
- 管理员分别为 3 条记录分配到不同学科（数学、英语、物理）
- 教师已注册为多学科教师
- 教师按学科筛选待审核错题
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
    print("E2E 04: 多学科教师筛选")
    print("========================================\n")

    if not login_admin() or not login_user() or not login_teacher():
        t.fail("三方登录")
        return 1

    # Step 0: 确保教师已注册为多学科教师 (数学/英语/物理)
    print("\n--- Step 0: 注册多学科教师 ---")
    from lib.test_helpers import get_user_by_phone, admin_login
    admin_headers = admin_login()
    teacher_user = get_user_by_phone(admin_headers, TEACHER_PHONE)
    if teacher_user:
        register_teacher(teacher_user['userId'],
                         phone=TEACHER_PHONE,
                         subjects=[2, 3, 4],
                         username="测试教师")
        print("  ✅ 教师已配置多学科 [2, 3, 4]")
    else:
        t.fail("未找到教师用户")
        return 1

    student_id = "test-student-1"
    subjects = [2, 3, 4]  # 数学、英语、物理
    grades = [3, 3, 7]
    record_ids = []

    # Step 1: 学生上传 3 条记录
    print("\n--- Step 1: 学生上传 3 条不同学科的记录 ---")
    fixtures = ["test_image.png", "test_image_1.png", "test_image_2.png"]
    for i in range(3):
        presigned = get_presigned_url()
        staging = upload_staging_image(presigned, f"e2e04-img-{i}", fixture=fixtures[i])
        resp = submit_images(student_id, [staging])
        rid = resp.get("uploadRecordId")
        if rid:
            record_ids.append(rid)
        time.sleep(1)

    t.check("3 条记录均创建成功", len(record_ids), 3)
    if len(record_ids) != 3:
        return 1

    # Step 2: 等待 Worker 完成
    print("\n--- Step 2: 等待 Worker 处理完成 ---")
    deadline = time.time() + 30
    all_completed = False
    while time.time() < deadline:
        for rid in record_ids:
            status = psql_student(
                f"SELECT status FROM image_upload_record WHERE id = '{rid}';"
            )
            status_int = int(status) if status else 0
            if status_int not in (3, 4):
                break
        else:
            all_completed = True
            break
        time.sleep(1)
    t.check("3 条记录均进入 Completed", all_completed, True)

    # Step 3: 管理员分别为 3 条记录分配不同学科
    print("\n--- Step 3: 管理员分别为 3 条记录分配不同学科 ---")
    for i, rid in enumerate(record_ids):
        assign_resp = curl("POST",
            f"{SERVICES['admin_portal']}/api/admin/oss-upload-records/{rid}/assign",
            headers={"Content-Type": "application/json", "X-Admin-API-Key": ADMIN_API_KEY},
            data={
                "studentId": student_id,
                "assignments": [
                    {
                        "subject": subjects[i],
                        "grade": grades[i],
                        "imageIndices": [0]
                    }
                ]
            }
        )
        t.check(f"分配记录 {i+1} ({subjects[i]}/{grades[i]})", assign_resp.get("success"), True)

    # Step 4: 等待教师审核列表更新
    time.sleep(2)

    # Step 5: 教师按学科筛选
    print("\n--- Step 5: 教师按学科筛选 ---")
    teacher_token = login_teacher()

    pending_all = curl("GET",
        f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews",
        token=teacher_token
    )
    total_all = pending_all.get("total", 0) if pending_all else 0
    t.check("全部学科待审核 ≥ 3", total_all >= 3, True)

    pending_math = curl("GET",
        f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews?subjects=2",
        token=teacher_token
    )
    total_math = pending_math.get("total", 0) if pending_math else 0
    t.check("数学(2)待审核 ≥ 1", total_math >= 1, True)

    pending_english = curl("GET",
        f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews?subjects=3",
        token=teacher_token
    )
    total_english = pending_english.get("total", 0) if pending_english else 0
    t.check("英语(3)待审核 ≥ 1", total_english >= 1, True)

    pending_physics = curl("GET",
        f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews?subjects=4",
        token=teacher_token
    )
    total_physics = pending_physics.get("total", 0) if pending_physics else 0
    t.check("物理(4)待审核 ≥ 1", total_physics >= 1, True)

    print("\n========================================")
    passed = sum(1 for r in t.results if r["ok"])
    total = len(t.results)
    print(f"  E2E 04 结果: {passed}/{total} 通过")
    print("========================================\n")
    return 0 if passed == total else 1


if __name__ == "__main__":
    sys.exit(main())
