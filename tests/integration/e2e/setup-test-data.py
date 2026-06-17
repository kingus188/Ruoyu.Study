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

    print("\nStep 1: 等待 MockIdentity 服务...")
    if not wait_for_service(SERVICES['mock_identity'], "MockIdentity", max_attempts=20):
        print("❌ MockIdentity 服务未启动，请先运行 start-all.sh")
        return 1

    print("\nStep 2: 管理员登录...")
    admin_token = admin_login()
    if not admin_token:
        print("❌ 管理员登录失败")
        return 1
    print("✅ 管理员登录成功")

    print("\nStep 3: 获取/创建学生实体...")
    student_id = get_or_create_student(STUDENT_ACCOUNT_ID)
    if student_id:
        print(f"  ✅ 学生实体: {student_id}")

    print("\nStep 4: 注册教师...")
    register_teacher("teacher", subjects=[3], username="测试教师")
    print("  ✅ 教师注册完成")

    print("\n" + "=" * 60)
    print("  测试账号信息")
    print("=" * 60)
    print(f"\n🔑 管理员: admin / admin123 (MockIdentity)")
    print(f"👨‍🎓 学生: {STUDENT_PHONE} / {SMS_CODE}")
    print(f"👨‍🏫 教师: {TEACHER_PHONE} / {SMS_CODE}")

    print("\n✅ 测试数据设置完成！")
    print("\n现在可以运行 E2E 测试了:")
    print("  python3 tests/integration/e2e/01-manual-assignment.py")
    print("  python3 tests/integration/e2e/02-mistake-rejection.py")
    print("  python3 tests/integration/e2e/04-multi-subject-teacher.py")
    return 0


if __name__ == "__main__":
    sys.exit(main())
