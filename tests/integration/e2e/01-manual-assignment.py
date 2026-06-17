#!/usr/bin/env python3
import sys
import os
import time

sys.path.insert(0, os.path.dirname(__file__))
from lib.test_helpers import *

t = TestResult()

print("=== E2E 测试: 管理员手动分配错题 + 教师审核 ===\n")

print("Step 0: 清理数据...")
clean_all()
print("  ✅ 数据清理完成")

print("\nStep 1: Admin 登录...")
admin_token = admin_login()
if not admin_token:
    print("  ❌ 管理员登录失败")
    sys.exit(1)
print("  ✅ 管理员登录成功")

print("\nStep 2: 获取/创建学生实体...")
student_id = get_or_create_student(STUDENT_ACCOUNT_ID)
print(f"  学生ID: {student_id}")

print("\nStep 3: 注册教师...")
register_teacher("teacher", subjects=[3], username="测试教师")
print("  ✅ 教师注册完成")

print("\nStep 4: 学生登录并上传图片...")
student_token = sms_login(phone=STUDENT_PHONE, role="student")
if not student_token:
    print("  ❌ 学生登录失败")
    sys.exit(1)
print("  ✅ 学生登录成功")

upload_record_id = upload_image(student_token, student_id, fixture="test_image_1.png")
print(f"  上传记录ID: {upload_record_id}")

time.sleep(15)

print("\nStep 5: 验证上传记录状态 (status=3 已上传)...")
deadline = time.time() + 20
status_value = 1
while time.time() < deadline:
    record = get_upload_record(upload_record_id, student_id)
    if record:
        status_value = record.get('status', 0)
        if status_value in (3, 4):
            break
    time.sleep(1)
t.check("上传记录状态", status_value, 3)

time.sleep(5)

print("\nStep 6: 管理员手动分配为错题...")
assign_result = assign_mistake(upload_record_id, student_id, subject=3, grade=3)
t.check("分配成功", assign_result.get('success') if assign_result else False, True)

time.sleep(2)

print("\nStep 7: 验证错题已创建...")
mistake_items_resp = get_mistake_items_by_upload(upload_record_id)
mistake_count = 0
if mistake_items_resp and isinstance(mistake_items_resp, dict):
    items = mistake_items_resp.get('items', mistake_items_resp.get('mistakeItems', []))
    mistake_count = len(items)
elif mistake_items_resp and isinstance(mistake_items_resp, list):
    mistake_count = len(mistake_items_resp)
t.check("错题已创建", mistake_count, 1)

print("\nStep 8: 教师登录...")
teacher_token = sms_login(phone=TEACHER_PHONE, role="teacher")
if not teacher_token:
    print("  ❌ 教师登录失败")
    sys.exit(1)
print("  ✅ 教师登录成功")

print("\nStep 9: 查看待审核错题...")
pending = get_pending_reviews(teacher_token)
pending_total = pending.get('total', 0) if pending else 0
t.check("待审核错题数量", pending_total, 1)

print("\nStep 10: 查看审核详情并审核通过...")
review_detail = get_review_detail(teacher_token, upload_record_id)
items_key = 'items' if isinstance(review_detail, dict) and 'items' in review_detail else 'data'
mistake_items = review_detail.get(items_key, []) if isinstance(review_detail, dict) else []

if mistake_items:
    mistake_item_id = mistake_items[0]['id']
    print(f"  审核错题 ID: {mistake_item_id}")

    review_result = review_mistake(teacher_token, mistake_item_id, status=2, comment="确认错题")
    t.check("审核成功", review_result.get('success') if review_result else False, True)

    print("\nStep 11: 完成审核（触发图片迁移 + 从上传记录移除已处理图片）...")
    complete_result = complete_review(teacher_token, upload_record_id)
    t.check("完成审核成功", complete_result.get('success') if complete_result else False, True)

    time.sleep(2)

    print("\nStep 12: 验证错题状态为已确认...")
    mistake_items_resp2 = get_mistake_items_by_upload(upload_record_id)
    review_status = None
    if mistake_items_resp2 and isinstance(mistake_items_resp2, dict):
        items2 = mistake_items_resp2.get('items', mistake_items_resp2.get('mistakeItems', []))
        if items2:
            review_status = items2[0].get('reviewStatus')
    elif mistake_items_resp2 and isinstance(mistake_items_resp2, list) and mistake_items_resp2:
        review_status = mistake_items_resp2[0].get('reviewStatus')
    t.check("错题状态为已确认(2)", review_status, 2)
else:
    print("  ❌ 未找到待审核错题")
    t.check("找到待审核错题", False, True)

print()
t.summary()
sys.exit(0 if t.failed == 0 else 1)
