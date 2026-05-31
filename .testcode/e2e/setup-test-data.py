#!/usr/bin/env python3
"""
测试数据设置脚本
自动创建测试账号和数据
"""

import requests
import json
import time
import sys
import os

# 配置
IDENTITY_URL = "http://localhost:5002"
ADMIN_PORTAL_URL = "http://localhost:5020"
COOKIE_FILE = "/tmp/test_admin_cookie.txt"

def print_step(message):
    print(f"\n{'='*60}")
    print(f"  {message}")
    print(f"{'='*60}")

def print_success(message):
    print(f"\n✅ {message}")

def print_error(message):
    print(f"\n❌ {message}")

def wait_for_service(url, service_name, max_attempts=30):
    """等待服务启动"""
    print(f"等待 {service_name} 服务启动...")
    for attempt in range(max_attempts):
        try:
            response = requests.get(f"{url}/health", timeout=2)
            if response.status_code in [200, 404]:
                print_success(f"{service_name} 服务已就绪")
                return True
        except:
            pass
        print(f"  尝试 {attempt + 1}/{max_attempts}...")
        time.sleep(2)
    print_error(f"{service_name} 服务启动超时")
    return False

def admin_login():
    """管理员登录"""
    print_step("管理员登录")
    login_data = {
        "username": "admin",
        "password": "Admin@2026",
        "rememberMe": False
    }
    try:
        session = requests.Session()
        response = session.post(
            f"{IDENTITY_URL}/api/admin/session/login",
            json=login_data,
            headers={"Content-Type": "application/json"},
            timeout=10
        )
        if response.status_code == 200:
            print_success("管理员登录成功")
            return session
        else:
            print_error(f"管理员登录失败: {response.status_code} - {response.text}")
            return None
    except Exception as e:
        print_error(f"登录异常: {e}")
        return None

def create_phone_user(session, phone, display_name, nickname, remark):
    """创建手机用户"""
    print(f"\n创建手机用户: {phone}")
    data = {
        "phone": phone,
        "displayName": display_name,
        "nickname": nickname,
        "remark": remark
    }
    try:
        response = session.post(
            f"{IDENTITY_URL}/api/admin/users/phone",
            json=data,
            headers={"Content-Type": "application/json"},
            timeout=10
        )
        if response.status_code == 200:
            result = response.json()
            print_success(f"用户创建成功: {result.get('userId')}")
            return result
        elif response.status_code == 400 and "already registered" in response.text:
            print(f"  用户已存在，跳过创建")
            return get_user_by_phone(session, phone)
        else:
            print_error(f"创建用户失败: {response.status_code} - {response.text}")
            return None
    except Exception as e:
        print_error(f"创建用户异常: {e}")
        return None

def get_user_by_phone(session, phone):
    """通过手机号获取用户"""
    try:
        response = session.get(
            f"{IDENTITY_URL}/api/admin/users",
            params={"phone": phone, "page": 1, "pageSize": 10},
            timeout=10
        )
        if response.status_code == 200:
            data = response.json()
            items = data.get("items", [])
            if items:
                return items[0]
        return None
    except Exception as e:
        print_error(f"获取用户异常: {e}")
        return None

def register_teacher(teacher_user_id, phone):
    """在教师门户注册教师"""
    print(f"\n注册教师: {phone}")
    try:
        # 先登录获取token
        login_response = requests.post(
            "http://localhost:5004/api/auth/sms-login",
            json={"phone": phone, "code": "666666"},
            headers={"Content-Type": "application/json"},
            timeout=10
        )
        if login_response.status_code == 200:
            login_data = login_response.json()
            token = login_data.get("accessToken")
            if token:
                # 使用admin key注册
                register_data = {
                    "userId": teacher_user_id,
                    "phone": phone,
                    "subjects": [3],  # 3 = 英语
                    "username": "测试教师"
                }
                headers = {
                    "Content-Type": "application/json",
                    "X-Admin-Key": "test-admin-key-2026"
                }
                response = requests.post(
                    "http://localhost:5004/api/admin/teachers/by-user",
                    json=register_data,
                    headers=headers,
                    timeout=10
                )
                if response.status_code in [200, 201, 409]:  # 409 = 已存在
                    print_success("教师注册成功")
                    return True
                else:
                    print(f"  教师注册响应: {response.status_code} - {response.text}")
                    return False
    except Exception as e:
        print_error(f"注册教师异常: {e}")
    return False

def main():
    print_step("测试数据设置脚本")
    print("本脚本将自动创建测试所需的账号和数据")

    # 1. 等待服务启动
    if not wait_for_service(IDENTITY_URL, "Identity", max_attempts=20):
        print_error("Identity服务未启动，请先运行 start-all.sh")
        return 1

    # 2. 管理员登录
    session = admin_login()
    if not session:
        return 1

    # 3. 创建测试用户
    print_step("创建测试用户")

    # 创建学生用户
    student_user = create_phone_user(
        session,
        "13800001111",
        "测试学生",
        "学生用户",
        "E2E测试学生账号"
    )

    # 创建教师用户
    teacher_user = create_phone_user(
        session,
        "13800002222",
        "测试教师",
        "教师用户",
        "E2E测试教师账号"
    )

    # 4. 注册教师（如果有教师门户）
    if teacher_user:
        print_step("注册教师")
        register_teacher(teacher_user.get("userId"), "13800002222")

    # 5. 显示用户信息
    print_step("测试用户信息")
    print("\n📋 测试账号列表:")
    print("\n🔑 管理员账号:")
    print("   用户名: admin")
    print("   密码: Admin@2026")

    if student_user:
        print("\n👨‍🎓 学生账号:")
        print(f"   手机号: 13800001111")
        print("   验证码: 666666")
        print(f"   用户ID: {student_user.get('userId')}")

    if teacher_user:
        print("\n👨‍🏫 教师账号:")
        print(f"   手机号: 13800002222")
        print("   验证码: 666666")
        print(f"   用户ID: {teacher_user.get('userId')}")

    print_step("设置完成")
    print("\n✅ 测试数据设置完成！")
    print("\n现在可以运行E2E测试了:")
    print("  ./.testcode/run_test1.sh")

    return 0

if __name__ == "__main__":
    sys.exit(main())
