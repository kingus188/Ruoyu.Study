# AI 集成测试指南

## 概述

本指南面向 AI Agent，提供完整的集成测试执行流程。通过 Mock 服务替代真实外部依赖，实现无需 PostgreSQL、MinIO、Identity Server 的轻量化测试环境。

## 环境要求

| 依赖 | 版本 | 验证命令 |
|------|------|---------|
| .NET SDK | 8.0+ | `dotnet --version` |
| Python 3 | 3.8+ | `python3 --version` |

无需 PostgreSQL、MinIO、Identity Server。

## 快速开始

### 1. 启动环境

```bash
./tests/integration/scripts/start-integration-env.sh
```

等待输出 "Environment ready." 后继续。脚本会自动：
- 启动 MockS3Server（端口 8333）
- 启动 MockIdentity（端口 5020）
- 等待两个服务健康检查通过（最多 30 秒）
- 保存进程 PID 到 `.mock-s3.pid` 和 `.mock-identity.pid`

### 2. 运行测试

```bash
./tests/integration/scripts/run-integration-tests.sh
```

该脚本自动完成：启动环境 → 逐个运行 E2E 测试 → 收集结果 → 清理环境。

### 3. 停止环境

```bash
./tests/integration/scripts/stop-integration-env.sh
```

## Mock 服务配置

### MockIdentity（端口 5020）

| 端点 | 方法 | 说明 |
|------|------|------|
| `/api/auth/login` | POST | 用户名密码登录（admin/admin123） |
| `/api/auth/sms-login` | POST | SMS 登录（验证码 123456） |
| `/.well-known/jwks.json` | GET | JWKS 公钥 |

预置用户：
- admin/admin123 → role=admin
- 任意手机号 + 验证码 123456 → role=student
- 任意手机号 + 验证码 123456 + role=teacher → role=teacher

### MockS3Server（端口 8333）

兼容 S3 协议的内存文件存储，数据在进程退出后丢失。

| 端点 | 方法 | 说明 |
|------|------|------|
| `/health` | GET | 健康检查 |
| `/{bucket}` | PUT | 创建存储桶 |
| `/{bucket}` | GET | 列出对象（XML 格式） |
| `/{bucket}/{key}` | PUT | 上传对象 |
| `/{bucket}/{key}` | GET | 下载对象 |
| `/{bucket}/{key}` | DELETE | 删除对象 |
| `/presign` | GET | 获取预签名 URL |

默认创建 `ruoyu-study` 存储桶。

## E2E 测试执行

### 执行单个测试

```bash
cd tests/integration/e2e
python3 01-manual-assignment.py
```

### 执行全部测试

```bash
./tests/integration/scripts/run-integration-tests.sh
```

### 判断结果

- 退出码 0 = 通过
- 退出码非 0 = 失败
- 输出中包含 "PASS" 或 "FAIL" 关键字

## 常见失败场景

| 场景 | 原因 | 排查方法 |
|------|------|---------|
| Connection refused | Mock 服务未启动 | 运行 `start-integration-env.sh` |
| 401 Unauthorized | Token 过期 | 重新获取 token |
| 502 Bad Gateway | 待测服务未启动 | 启动 Student/Mistake 服务 |
| Timeout | 服务响应慢 | 增加超时时间 |
| MockS3 返回 404 | 存储桶不存在 | 确认 `ruoyu-study` 存储桶已自动创建 |

## 新增测试场景编写规范

1. 在 `tests/integration/e2e/` 下创建新的 Python 文件
2. 文件名格式：`{序号}-{场景名}.py`
3. 导入 `test_helpers` 使用公共函数
4. 每个测试函数返回 0（成功）或 1（失败）
5. 使用 `clean_db()` 和 `clean_oss()` 清理测试数据
6. 使用 `admin_login()` 或 `sms_login()` 获取认证
7. 通过 gRPC/HTTP 接口验证结果，不直接查库

### 示例模板

```python
#!/usr/bin/env python3
import sys
sys.path.insert(0, 'lib')
from test_helpers import *

def main():
    t = TestResult()
    clean_all()

    # 获取认证
    admin_headers = admin_login()
    student_token = sms_login("http://localhost:5003", "13800001111")

    # 执行业务操作
    # ...

    # 验证结果
    t.check("场景名称", actual_value, expected_value)

    # 输出结果
    passed = t.summary()
    return 0 if passed else 1

if __name__ == "__main__":
    sys.exit(main())
```
