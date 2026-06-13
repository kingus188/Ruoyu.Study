#!/usr/bin/env python3
import sys
import os
import time

sys.path.insert(0, os.path.dirname(__file__))
from lib.test_helpers import *

t = TestResult()

print("=== E2E 测试: 教师驳回错题 ===\n")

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
    teacher_user = create_phone_user(admin_headers, TEACHER_PHONE, "测试教师", "教师用户", "E2E测试")

student_user_id = student_user['userId']
teacher_user_id = teacher_user['userId']

print("\nStep 2: 获取/创建学生实体...")
student_id = get_or_create_student(student_user_id)
print(f"  学生ID: {student_id}")

print("\nStep 3: 注册教师...")
register_teacher(teacher_user_id, subjects=[3], username="测试教师")
print("  ✅ 教师注册完成")

print("\nStep 4: 学生登录并上传图片...")
student_token = sms_login(SERVICES['user_portal'], STUDENT_PHONE)
if not student_token:
    print("  ❌ 学生登录失败")
    sys.exit(1)
upload_record_id = upload_image(student_token, student_id)
print(f"  上传记录ID: {upload_record_id}")

time.sleep(3)

print("\nStep 5: 管理员分配为错题...")
assign_result = assign_mistake(upload_record_id, student_id, subject=3, grade=3)
t.check("分配成功", assign_result.get('success') if assign_result else False, True)

time.sleep(2)

mistake_count = psql_mistake(f"SELECT COUNT(*) FROM mistake_item WHERE source_upload_id = '{upload_record_id}';")
t.check("错题已创建", int(mistake_count) if mistake_count else 0, 1)

print("\nStep 6: 教师登录...")
teacher_token = sms_login(SERVICES['teacher_portal'], TEACHER_PHONE)
if not teacher_token:
    print("  ❌ 教师登录失败")
    sys.exit(1)

print("\nStep 7: 查看审核详情...")
review_detail = get_review_detail(teacher_token, upload_record_id)
items_key = 'items' if isinstance(review_detail, dict) and 'items' in review_detail else 'data'
mistake_items = review_detail.get(items_key, []) if isinstance(review_detail, dict) else []

if not mistake_items:
    print("  ❌ 未找到待审核错题")
    sys.exit(1)

mistake_item_id = mistake_items[0]['id']
print(f"  错题 ID: {mistake_item_id}")

print("\nStep 8: 教师驳回错题（驳回后自动删除错题 + 退回上传记录）...")
reject_result = review_mistake(teacher_token, mistake_item_id, status=3, comment="不是错题")
t.check("驳回成功", reject_result.get('success') if reject_result else False, True)

time.sleep(2)

print("\nStep 9: 验证错题已被删除...")
mistake_count = psql_mistake(f"SELECT COUNT(*) FROM mistake_item WHERE source_upload_id = '{upload_record_id}';")
t.check("错题已删除", int(mistake_count) if mistake_count else 0, 0)

print("\nStep 10: 验证上传记录状态为已退回 (status=5)...")
record_status = psql_student(f"SELECT status FROM image_upload_record WHERE id = '{upload_record_id}';")
t.check("上传记录已退回(status=5)", record_status, "5")

print()
t.summary()
sys.exit(0 if t.failed == 0 else 1)
