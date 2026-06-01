#!/usr/bin/env python3
import sys
import os
import time
import json

sys.path.insert(0, os.path.dirname(__file__))
from lib.test_helpers import *

t = TestResult()

print("=== E2E 测试: 多学科教师筛选 ===\n")

print("Step 0: 清理数据...")
clean_all()
print("  ✅ 数据清理完成")

print("\nStep 1: Admin 登录并获取用户信息...")
admin_headers = admin_login()
student_user = get_user_by_phone(admin_headers, STUDENT_PHONE)
teacher_user = get_user_by_phone(admin_headers, TEACHER_PHONE)

if not student_user:
    student_user = create_phone_user(admin_headers, STUDENT_PHONE, "测试学生", "学生用户", "E2E测试")
if not teacher_user:
    teacher_user = create_phone_user(admin_headers, TEACHER_PHONE, "多学科测试教师", "教师用户", "E2E测试")

student_user_id = student_user['userId']
teacher_user_id = teacher_user['userId']
print(f"  学生用户ID: {student_user_id}")
print(f"  教师用户ID: {teacher_user_id}")

print("\nStep 2: 获取/创建学生实体...")
student_id = get_or_create_student(student_user_id)
print(f"  学生ID: {student_id}")

print("\nStep 3: 注册教师（数学(2)、英语(3)、物理(4)）...")
register_teacher(teacher_user_id, subjects=[2, 3, 4], username="多学科测试教师")
print("  ✅ 教师注册完成")

print("\nStep 4: 学生登录...")
student_token = sms_login(SERVICES['user_portal'], STUDENT_PHONE)
if not student_token:
    print("  ❌ 学生登录失败")
    sys.exit(1)
print("  ✅ 学生登录成功")

upload_record_ids = []
subjects = [2, 3, 4]
grades = [3, 3, 7]

print("\nStep 5: 学生上传 3 条不同学科的记录...")
for i in range(3):
    print(f"  上传记录 {i+1}...")
    record_id = upload_image(student_token, student_id)
    upload_record_ids.append(record_id)
    print(f"  记录ID: {record_id}")

time.sleep(4)
print(f"\n  ✅ 成功上传 {len(upload_record_ids)} 条记录")

print("\nStep 6: 管理员分别为 3 条记录分配不同学科...")
for i in range(3):
    record_id = upload_record_ids[i]
    subject = subjects[i]
    grade = grades[i]
    print(f"  记录 {record_id} 分配为科目 {subject}, 年级 {grade}")
    assign_result = assign_mistake(record_id, student_id, subject=subject, grade=grade)
    print(f"  分配结果: {assign_result}")

time.sleep(2)

print("\nStep 7: 教师登录...")
teacher_token = sms_login(SERVICES['teacher_portal'], TEACHER_PHONE)
if not teacher_token:
    print("  ❌ 教师登录失败")
    sys.exit(1)
print("  ✅ 教师登录成功")

print("\n=== Step 8: 测试科目筛选功能 ===")

pending_all = get_pending_reviews(teacher_token)
total_all = pending_all.get('total', 0) if pending_all else 0
t.check("全部科目待审核", total_all, 3)

pending_math = get_pending_reviews(teacher_token, subjects="2")
total_math = pending_math.get('total', 0) if pending_math else 0
t.check("数学待审核", total_math, 1)

pending_english = get_pending_reviews(teacher_token, subjects="3")
total_english = pending_english.get('total', 0) if pending_english else 0
t.check("英语待审核", total_english, 1)

pending_physics = get_pending_reviews(teacher_token, subjects="4")
total_physics = pending_physics.get('total', 0) if pending_physics else 0
t.check("物理待审核", total_physics, 1)

pending_math_physics = get_pending_reviews(teacher_token, subjects="2,4")
total_math_physics = pending_math_physics.get('total', 0) if pending_math_physics else 0
t.check("数学+物理待审核", total_math_physics, 2)

pending_none = get_pending_reviews(teacher_token, subjects="1")
total_none = pending_none.get('total', 0) if pending_none else 0
t.check("语文待审核(无权限)", total_none, 0)

print("\n=== Step 9: 审核数学错题 ===")
review_detail_math = get_review_detail(teacher_token, upload_record_ids[0])
math_items = review_detail_math.get('items', []) if isinstance(review_detail_math, dict) else []

if math_items:
    math_mistake_id = math_items[0]['id']
    review_mistake(teacher_token, math_mistake_id, status=2)
    complete_review(teacher_token, upload_record_ids[0])
    time.sleep(2)

print("\nStep 10: 检查错题列表筛选...")
mistake_list_math = curl("GET",
                         f"{SERVICES['teacher_portal']}/api/mistake/list?studentId={student_id}&page=1&pageSize=20&subject=2",
                         headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes_math = mistake_list_math.get('total', 0) if mistake_list_math else 0
t.check("数学错题列表", total_mistakes_math, 1)

mistake_list_english = curl("GET",
                            f"{SERVICES['teacher_portal']}/api/mistake/list?studentId={student_id}&page=1&pageSize=20&subject=3",
                            headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes_english = mistake_list_english.get('total', 0) if mistake_list_english else 0
t.check("英语错题列表(未审核)", total_mistakes_english, 0)

print()
t.summary()
sys.exit(0 if t.failed == 0 else 1)
