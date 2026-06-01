# 测试指南

## 目录结构

```
.testcode/
├── docs/                        # 文档
│   ├── README.md                # 本文件（测试指南入口）
│   └── e2e/                     # E2E 测试场景文档
│       ├── 01-manual-assignment.md
│       ├── 02-mistake-rejection.md
│       ├── 03-multi-image-mistake.md
│       ├── 04-multi-subject-teacher.md
│       ├── 05-upload-to-mistake.md
│       └── 06-batch-review-migration.md
├── e2e/                         # E2E 测试脚本（Python）
│   ├── lib/                     # 公共工具模块
│   │   ├── __init__.py
│   │   └── test_helpers.py      # 通用函数（登录、上传、审核、DB查询等）
│   ├── setup-test-data.py       # 测试数据设置
│   ├── 01-manual-assignment.py  # 管理员手动分配 + 教师审核
│   ├── 02-mistake-rejection.py  # 教师驳回错题
│   └── 04-multi-subject-teacher.py  # 多学科教师筛选
├── fixtures/                    # 测试固定数据（图片等）
│   ├── test_image.png
│   ├── test_image_1.png
│   ├── test_image_2.png
│   └── test_image_3.png
├── scripts/                     # 运维脚本
│   ├── start-all.sh             # 启动所有服务
│   ├── pre-commit.sh            # 提交前检查（编译+测试+Docker+E2E）
│   ├── docker-check.sh          # Dockerfile 语法检查
│   └── ops/                     # 运维工具
│       └── cleanup-legacy-data.sh  # 遗留数据清理
├── src/                         # 测试基础设施
│   ├── Ruoyu.Study.MockS3Server/   # S3 模拟服务
│   └── Ruoyu.Study.TestInfrastructure/  # 测试基础设施（LocalFileOssService）
└── .gitignore
```

## 快速开始

### 1. 启动服务

```bash
./.testcode/scripts/start-all.sh
```

### 2. 设置测试数据

```bash
python3 .testcode/e2e/setup-test-data.py
```

### 3. 运行 E2E 测试

```bash
# 管理员手动分配错题测试
python3 .testcode/e2e/01-manual-assignment.py

# 教师驳回错题测试
python3 .testcode/e2e/02-mistake-rejection.py

# 多学科教师筛选测试
python3 .testcode/e2e/04-multi-subject-teacher.py
```

### 4. 运行单元测试（提交前检查）

```bash
# 仅编译 + 单元测试
./.testcode/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# 完整检查（编译 + 测试 + Docker + E2E）
./.testcode/scripts/pre-commit.sh
```

## 测试账号

| 角色 | 登录方式 | 用户名/手机 | 密码/验证码 |
|------|---------|------------|------------|
| 管理员 | 用户名密码 | `admin` | `Admin@2026` |
| 学生 | 手机验证码 | `13800001111` | `666666` |
| 教师 | 手机验证码 | `13800002222` | `666666` |

测试环境验证码固定为 `666666`，无需实际发送短信。

## 服务端口

| 服务 | 端口 | 说明 |
|------|------|------|
| Mock S3 | 8333 | 模拟 S3 对象存储 |
| Identity (gRPC) | 5001 | 身份认证服务 |
| Identity (HTTP) | 5002 | 身份认证管理端 |
| User Portal | 5003 | 用户门户 |
| Teacher Portal | 5004 | 教师门户 |
| Student | 5005 | 学生服务 |
| Mistake (gRPC) | 5006 | 错题服务 |
| Mistake (HTTP) | 5007 | 错题管理端 |
| Admin Portal | 5020 | 管理门户 |

## E2E 公共工具模块

所有 E2E 脚本共享 `e2e/lib/test_helpers.py`，提供以下功能：

| 函数 | 说明 |
|------|------|
| `admin_login()` | 管理员登录，返回 cookie headers |
| `sms_login(portal_url, phone)` | 手机验证码登录，返回 token |
| `get_or_create_student(user_id)` | 获取或创建学生实体 |
| `register_teacher(user_id, ...)` | 注册教师 |
| `upload_image(token, student_id)` | 上传测试图片，返回 record_id |
| `assign_mistake(record_id, ...)` | 管理员分配错题 |
| `review_mistake(token, item_id, ...)` | 教师审核错题 |
| `complete_review(token, upload_id)` | 完成审核 |
| `clean_all()` | 清理数据库和 OSS |
| `TestResult` | 测试结果收集器，自动汇总 |

## 单元测试项目

| 项目 | 测试数 |
|------|--------|
| Admin.WebApi.Tests | 11 |
| QuantumZhou.Identity.Tests | 127 |
| Ruoyu.Study.Common.Tests | 35 |
| Ruoyu.Study.Mistake.Domain.Tests | 16 |
| QuestionBank.Test | 35 |
| Ruoyu.Study.Vocabulary.Domain.Tests | 20 |
| Ruoyu.Study.Homework.Domain.Tests | 22 |
| Ruoyu.Study.Student.Domain.Tests | - |
| TeacherWebApi.Tests | 14 |

## 提交前检查清单

- [ ] 单元测试全部通过
- [ ] 如修改核心流程，运行 E2E 测试
- [ ] 代码编译无错误
- [ ] 前端构建成功

## 常见问题

### 服务启动失败

```bash
# 检查端口占用
lsof -i :5001

# 重新启动
./.testcode/scripts/start-all.sh
```

### 验证码登录失败

确认使用固定验证码 `666666`，检查手机号是否已注册。

### 图片上传失败

检查 Mock S3 服务是否运行：`curl http://localhost:8333`

---

**最后更新：** 2026-05-31
