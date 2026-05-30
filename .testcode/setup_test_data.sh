#!/bin/bash
# 测试数据设置脚本（Shell版本）

set -e

IDENTITY_URL="http://localhost:5002"
COOKIE_FILE="/tmp/test_admin_cookie.txt"

print_step() {
    echo -e "\n============================================================"
    echo "  $1"
    echo "============================================================"
}

print_success() {
    echo -e "\n✅ $1"
}

print_error() {
    echo -e "\n❌ $1"
}

wait_for_service() {
    local url=$1
    local service_name=$2
    local max_attempts=30

    echo "等待 $service_name 服务启动..."
    for attempt in $(seq 1 $max_attempts); do
        if curl -s "$url/health > /dev/null 2>&1 || curl -s "$url" > /dev/null 2>&1; then
            print_success "$service_name 服务已就绪"
            return 0
        fi
        echo "  尝试 $attempt/$max_attempts..."
        sleep 2
    done
    print_error "$service_name 服务启动超时"
    return 1
}

admin_login() {
    print_step "管理员登录"
    curl -s -X POST "$IDENTITY_URL/api/admin/session/login \
        -H "Content-Type: application/json" \
        -d '{"username":"admin","password":"Admin@2026","rememberMe":false}' \
        -c "$COOKIE_FILE" > /dev/null 2>&1
    if [ $? -eq 0 ]; then
        print_success "管理员登录成功"
        return 0
    else
        print_error "管理员登录失败"
        return 1
    fi
}

create_phone_user() {
    local phone=$1
    local display_name=$2
    local nickname=$3
    local remark=$4
    
    echo -e "\n创建手机用户: $phone"
    response=$(curl -s -w "%{http_code}" -X POST "$IDENTITY_URL/api/admin/users/phone" \
        -H "Content-Type: application/json" \
        -b "$COOKIE_FILE" \
        -d "{\"phone\":\"$phone\",\"displayName\":\"$display_name\",\"nickname\":\"$nickname\",\"remark\":\"$remark\"}" 2>/dev/null)
    http_code=$(echo "$response" | tail -n 1)
    response_body=$(echo "$response" | head -n -1)
    
    if [ "$http_code" = "200" ]; then
        print_success "用户创建成功"
        return 0
    elif [ "$http_code" = "400" ] && echo "$response_body" | grep -q "already registered"; then
        echo "  用户已存在，跳过创建"
        return 0
    else
        print_error "创建用户失败: $http_code"
        return 1
    fi
}

main() {
    print_step "测试数据设置脚本"
    echo "本脚本将自动创建测试所需的账号和数据"

    # 1. 等待服务启动
    if ! wait_for_service "$IDENTITY_URL" "Identity"; then
        print_error "Identity服务未启动，请先运行 start-all.sh"
        return 1
    fi

    # 2. 管理员登录
    if ! admin_login; then
        return 1
    fi

    # 3. 创建测试用户
    print_step "创建测试用户"

    # 创建学生用户
    create_phone_user "13800001111" "测试学生" "学生用户" "E2E测试学生账号"

    # 创建教师用户
    create_phone_user "13800002222" "测试教师" "教师用户" "E2E测试教师账号"

    # 4. 显示用户信息
    print_step "测试用户信息"
    echo -e "\n📋 测试账号列表:"
    echo -e "\n🔑 管理员账号:"
    echo "   用户名: admin"
    echo "   密码: Admin@2026"

    echo -e "\n👨‍🎓 学生账号:"
    echo "   手机号: 13800001111"
    echo "   验证码: 666666"

    echo -e "\n👨‍🏫 教师账号:"
    echo "   手机号: 13800002222"
    echo "   验证码: 666666"

    print_step "设置完成"
    echo -e "\n✅ 测试数据设置完成！"
    echo -e "\n现在可以运行E2E测试了:"
    echo "  ./.testcode/run_test1.sh"

    return 0
}

main "$@"
