# 测试指南

## 目录结构

```
.testcode/
├── docs/                    # 文档
│   ├── README.md            # 本文件（测试指南入口）
│   └── e2e/                 # E2E 测试场景文档
│       ├── 01-manual-assignment.md
│       ├── 02-mistake-rejection.md
│       ├── 03-multi-image-mistake.md
│       ├── 04-multi-subject-teacher.md
│       ├── 05-upload-to-mistake.md
│       └── 06-batch-review-migration.md
├── scripts/                 # 运维脚本
│   ├── start-all.sh / .ps1  # 启动所有服务
│   ├── start-service.ps1    # 启动单个服务
│   ├── pre-commit.sh / .ps1 # 提交前检查
│   ├── verify.sh / .ps1     # 编译验证
│   ├── docker-check.sh      # Dockerfile 检查
│   ├── reset-data.ps1       # 重置测试数据
│   └── cleanup-legacy-data.sh  # 遗留数据清理（数据库级别运维脚本）
├── e2e/                     # E2E 测试脚本
│   ├── setup-test-data.py   # 测试数据设置
│   ├── 01-manual-assignment.sh
│   ├── 02-mistake-rejection.py
│   └── 04-multi-subject-teacher.py
├── fixtures/                # 测试固定数据（图片等）
├── src/                     # 测试基础设施
│   ├── Ruoyu.Study.MockS3Server/
│   └── Ruoyu.Study.TestInfrastructure/
└── .gitignore
```

## 快速开始

### 1. 启动服务

**Windows (PowerShell):**
```powershell
.\.testcode\scripts\start-all.ps1
```

**Linux/macOS:**
```bash
./.testcode/scripts/start-all.sh
```

### 2. 设置测试数据

```bash
python3 .testcode/e2e/setup-test-data.py
```

### 3. 运行 E2E 测试

```bash
# 手动指派错题测试
./.testcode/e2e/01-manual-assignment.sh

# 教师驳回错题测试
python3 .testcode/e2e/02-mistake-rejection.py

# 多学科教师测试
python3 .testcode/e2e/04-multi-subject-teacher.py
```

### 4. 运行单元测试

**Windows:**
```powershell
.\.testcode\scripts\pre-commit.ps1 -SkipDocker -SkipE2E
```

**Linux/macOS:**
```bash
./.testcode/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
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
lsof -i :5001  # Linux/macOS
netstat -ano | findstr :5001  # Windows

# 重新启动
.\.testcode\scripts\start-all.ps1
```

### 验证码登录失败

确认使用固定验证码 `666666`，检查手机号是否已注册。

### 图片上传失败

检查 Mock S3 服务是否运行：`curl http://localhost:8333`

---

**最后更新：** 2026-05-31
