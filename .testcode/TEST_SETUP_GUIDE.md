# 测试环境完整搭建指南

## 概述

本指南提供完整的测试环境搭建步骤，包括服务启动、测试数据创建、接口调用说明等。

## 环境准备

### 必需软件

- .NET 8 SDK
- Python 3 (可选，用于E2E测试脚本)
- 本地PostgreSQL (可选，使用内置SQLite也可运行)

## 服务启动

### 一键启动所有服务

```bash
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/start-all.sh
```

### 服务端口列表

| 服务 | 端口 | 说明 |
|------|------|------|
| Mock S3 | 8333 | 模拟S3对象存储 |
| Identity Service | 5001/5002 | 身份认证服务 |
| Student Service | 5005 | 学生服务 |
| Mistake Service | 5006/5007 | 错题服务 |
| User Portal | 5003 | 用户门户 |
| Teacher Portal | 5004 | 教师门户 |
| Admin Portal | 5020 | 管理门户 |

### 停止所有服务

```bash
cd /Users/phil/Code/git/Ruoyu.Study/.testcode
kill $(cat pid_*) 2>/dev/null || true
```

## Identity服务API说明

### 管理端登录

**接口**: `POST /api/admin/session/login`

**请求**:
```bash
curl -X POST http://localhost:5002/api/admin/session/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"Admin@2026"}' \
  -c /tmp/admin_cookie.txt
```

**默认管理员账号**:
- 用户名: `admin`
- 密码: `Admin@2026`

### 获取当前登录信息

**接口**: `GET /api/admin/session/me`

```bash
curl -X GET http://localhost:5002/api/admin/session/me \
  -b /tmp/admin_cookie.txt
```

### 创建用户名密码用户

**接口**: `POST /api/admin/users`

**请求**:
```bash
curl -X POST http://localhost:5002/api/admin/users \
  -H "Content-Type: application/json" \
  -b /tmp/admin_cookie.txt \
  -d '{
    "username": "testuser",
    "password": "TestPass123!",
    "displayName": "测试用户",
    "nickname": "测试",
    "remark": "E2E测试账号"
  }'
```

**密码要求**:
- 至少8个字符
- 包含大写字母
- 包含小写字母
- 包含数字或特殊字符

### 创建手机验证码用户

**接口**: `POST /api/admin/users/phone`

**请求**:
```bash
curl -X POST http://localhost:5002/api/admin/users/phone \
  -H "Content-Type: application/json" \
  -b /tmp/admin_cookie.txt \
  -d '{
    "phone": "13800001111",
    "displayName": "测试学生",
    "nickname": "学生用户",
    "remark": "学生E2E测试账号"
  }'
```

### 获取用户列表

**接口**: `GET /api/admin/users`

```bash
curl -X GET "http://localhost:5002/api/admin/users?page=1&pageSize=20" \
  -b /tmp/admin_cookie.txt
```

### 登出管理端

**接口**: `POST /api/admin/session/logout`

```bash
curl -X POST http://localhost:5002/api/admin/session/logout \
  -b /tmp/admin_cookie.txt
```

## 测试账号信息

### 预创建的测试账号

#### 管理员账号
- 用户名: `admin`
- 密码: `Admin@2026`

#### 学生账号（手机号登录）
- 手机号: `13800001111`
- 验证码: `666666` (测试环境固定验证码)
- 姓名: 测试学生
- 年级: 三年级

#### 教师账号（手机号登录）
- 手机号: `13800002222`
- 验证码: `666666` (测试环境固定验证码)
- 姓名: 测试教师
- 学科: 英语

## User Portal用户登录

### 发送验证码

**接口**: `POST /api/auth/send-sms`

```bash
curl -X POST http://localhost:5003/api/auth/send-sms \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111"}'
```

**注意**: 测试环境中，验证码固定为 `666666`，无需实际发送短信。

### 验证码登录

**接口**: `POST /api/auth/sms-login`

```bash
curl -X POST http://localhost:5003/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111","code":"666666"}'
```

## 完整测试流程

### 1. 快速创建测试数据

运行以下脚本快速创建测试账号和数据：

```bash
cd /Users/phil/Code/git/Ruoyu.Study
python3 .testcode/setup_test_data.py
```

### 2. 运行E2E测试

```bash
# 手动指派错题测试
./.testcode/run_test1.sh

# 教师驳回错题测试
python3 .testcode/run_test2.py
```

### 3. 运行单元测试

```bash
# 运行所有单元测试（跳过集成测试）
./scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

## 常见问题

### 问题1: 服务启动失败

**解决方案**:
```bash
# 检查端口占用
lsof -i :5001
lsof -i :5002

# 清理旧进程
cd .testcode && kill $(cat pid_*) 2>/dev/null || true
```

### 问题2: 验证码登录失败

**解决方案**: 确保使用固定验证码 `666666`

### 问题3: 数据库迁移失败

**解决方案**: 
```bash
# 删除数据库文件重新创建
rm -rf /path/to/database.db
# 重启服务自动迁移
```

## 日志查看

服务日志位置: `.testcode/logs/`

```bash
# 查看Identity服务日志
tail -f .testcode/logs/identity.log

# 查看Mock S3日志
tail -f .testcode/logs/mock_s3.log
```
