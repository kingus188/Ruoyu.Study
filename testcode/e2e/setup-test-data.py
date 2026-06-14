#!/usr/bin/env python3
import sys
import os

sys.path.insert(0, os.path.dirname(__file__))
from lib.test_helpers import *

def main():
    print("=" * 60)
    print("  测试数据设置脚本")
    print("=" * 60)
    print("\n本脚本将自动创建测试所需的账号和数据")

    print("\nStep 1: 等待 Identity 服务...")
    if not wait_for_service(SERVICES['identity_http'], "Identity", max_attempts=20):
        print("❌ Identity 服务未启动，请先运行 start-all.sh")
        return 1

    print("\nStep 2: 管理员登录...")
    admin_headers = admin_login()
    if not admin_headers:
        print("❌ 管理员登录失败")
        return 1
    print("✅ 管理员登录成功")

    print("\nStep 3: 创建测试用户...")
    student_user = get_user_by_phone(admin_headers, STUDENT_PHONE)
    if not student_user:
        student_user = create_phone_user(admin_headers, STUDENT_PHONE,
                                         "测试学生", "学生用户", "E2E测试学生账号")
        if student_user:
            print(f"  ✅ 学生用户创建成功: {student_user.get('userId')}")
    else:
        print(f"  ℹ️  学生用户已存在: {student_user.get('userId')}")

    teacher_user = get_user_by_phone(admin_headers, TEACHER_PHONE)
    if not teacher_user:
        teacher_user = create_phone_user(admin_headers, TEACHER_PHONE,
                                         "测试教师", "教师用户", "E2E测试教师账号")
        if teacher_user:
            print(f"  ✅ 教师用户创建成功: {teacher_user.get('userId')}")
    else:
        print(f"  ℹ️  教师用户已存在: {teacher_user.get('userId')}")

    print("\nStep 4: 注册教师...")
    if teacher_user:
        register_teacher(teacher_user['userId'], subjects=[3], username="测试教师")
        print("  ✅ 教师注册完成")

    print("\nStep 5: 创建学生实体...")
    if student_user:
        student_id = get_or_create_student(student_user['userId'])
        if student_id:
            print(f"  ✅ 学生实体: {student_id}")

    print("\n" + "=" * 60)
    print("  测试账号信息")
    print("=" * 60)
    print(f"\n🔑 管理员: admin / {ADMIN_PASSWORD}")
    print(f"👨‍🎓 学生: {STUDENT_PHONE} / {SMS_CODE}")
    print(f"👨‍🏫 教师: {TEACHER_PHONE} / {SMS_CODE}")

    print("\n✅ 测试数据设置完成！")
    print("\n现在可以运行 E2E 测试了:")
    print("  python3 .testcode/e2e/01-manual-assignment.py")
    print("  python3 .testcode/e2e/02-mistake-rejection.py")
    print("  python3 .testcode/e2e/04-multi-subject-teacher.py")
    return 0


if __name__ == "__main__":
    sys.exit(main())
