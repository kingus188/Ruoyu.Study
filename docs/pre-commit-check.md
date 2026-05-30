# 提交前检查规格 (Pre-Commit Check Specification)

本文档定义了代码提交前必须通过的检查项目，确保代码质量和系统稳定性。

## 目录

- [概述](#概述)
- [检查阶段](#检查阶段)
- [阶段1：代码编译验证](#阶段1代码编译验证)
- [阶段2：单元测试](#阶段2单元测试)
- [阶段3：Docker 镜像构建](#阶段3docker-镜像构建)
- [阶段4：端到端测试](#阶段4端到端测试)
- [可选检查](#可选检查)
- [快速失败机制](#快速失败机制)

## 概述

### 目的
- 确保所有代码在提交前经过完整验证
- 防止有问题的代码进入代码库
- 提高系统稳定性和代码质量

### 检查环境要求
- .NET SDK 8.0+
- Docker (用于 Docker 镜像构建)
- bash/zsh (Mac/Linux) 或 PowerShell (Windows)

## 检查阶段

### 检查流程图

```
开始
  │
  ▼
阶段1: 代码编译验证
  │
  ├─ 失败? ─┬─ 是 ─→ 终止提交
  │          │
  │          └─ 否
  ▼
阶段2: 单元测试
  │
  ├─ 失败? ─┬─ 是 ─→ 终止提交
  │          │
  │          └─ 否
  ▼
阶段3: Docker 镜像构建
  │
  ├─ 失败? ─┬─ 是 ─→ 终止提交
  │          │
  │          └─ 否
  ▼
阶段4: 端到端测试 (可选，默认跳过)
  │
  ├─ 失败? ─┬─ 是 ─→ 终止提交
  │          │
  │          └─ 否
  ▼
完成 - 允许提交
```

## 阶段1：代码编译验证

### 目标
确保所有项目代码能够成功编译。

### 验证内容

#### 后端 (.NET) 项目
所有解决方案必须编译成功：

| 序号 | 解决方案路径 | 说明 |
|------|-------------|------|
| 1 | `backend/QuantumZhou.Identity/QuantumZhou.Identity.sln` | 身份认证服务 |
| 2 | `backend/ruoyu.student/Ruoyu.Study.Student.sln` | 学生服务 |
| 3 | `backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln` | 错题服务 |
| 4 | `backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln` | 题库服务 |
| 5 | `backend/ruoyu.homework/Ruoyu.Study.Homework.sln` | 作业服务 |
| 6 | `backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln` | 词汇服务 |
| 7 | `admin_portal/AdminPortal.sln` | 管理门户 |
| 8 | `user_portal/UserPortal.sln` | 用户门户 |
| 9 | `teacher_portal/TeacherPortal.sln` | 教师门户 |

#### 前端 (Vue/TypeScript) 项目
| 序号 | 项目路径 | 说明 |
|------|---------|------|
| 1 | `admin_portal/frontend/` | 管理门户前端 |
| 2 | `user_portal/frontend/` | 用户门户前端 |
| 3 | `teacher_portal/frontend/` | 教师门户前端 |

### 命令

```bash
# 后端编译
for sln in backend/.../*.sln admin_portal/*.sln user_portal/*.sln teacher_portal/*.sln; do
    dotnet build "$sln" --configuration Release
done

# 前端编译
cd admin_portal/frontend && npm run build
cd user_portal/frontend && npm run build
cd teacher_portal/frontend && npm run build
```

### 失败标准
- 任何项目编译失败
- 编译过程中出现错误

---

## 阶段2：单元测试

### 目标
确保所有单元测试通过。

### 验证内容

#### 后端测试项目
| 序号 | 测试项目路径 | 说明 |
|------|-------------|------|
| 1 | `admin_portal/test/Admin.WebApi.Tests/` | 管理门户测试 |
| 2 | `backend/QuantumZhou.Identity/test/` | 身份认证测试 |
| 3 | `backend/ruoyu.common/test/` | 公共库测试 |
| 4 | `backend/ruoyu.mistake/test/` | 错题服务测试 |
| 5 | `backend/ruoyu.questionBank/test/` | 题库服务测试 |
| 6 | `backend/ruoyu.student/test/` | 学生服务测试 |
| 7 | `backend/ruoyu.vocabulary/test/` | 词汇服务测试 |
| 8 | `backend/ruoyu.homework/test/` | 作业服务测试 |
| 9 | `user_portal/test/` | 用户门户测试 |
| 10 | `teacher_portal/test/` | 教师门户测试 |

### 命令

```bash
dotnet test --configuration Release --verbosity normal
```

### 覆盖率要求（建议）
- 建议覆盖率 >= 70%
- 使用 `coverage.sh` (Mac/Linux) 或 `coverage.ps1` (Windows) 生成报告

### 失败标准
- 任何测试用例失败
- 测试无法运行

---

## 阶段3：Docker 镜像构建

### 目标
确保所有 Docker 镜像能够成功构建。

### 验证内容

#### API 服务
| 序号 | 服务名称 | Dockerfile 路径 |
|------|---------|----------------|
| 1 | quantumzhou.identity | `scripts/2.identity/1.build/Dockerfile` |
| 2 | ruoyu.study.student | `scripts/3.student/1.build/Dockerfile` |
| 3 | ruoyu.homework | `scripts/4.homework/1.build/Dockerfile` |
| 4 | ruoyu.mistake | `scripts/5.mistake/1.build/Dockerfile` |
| 5 | ruoyu.questionbank | `scripts/6.questionbank/1.build/Dockerfile` |
| 6 | ruoyu.vocabulary | `scripts/7.vocabulary/1.build/Dockerfile` |
| 7 | ruoyu.teacher.api | `scripts/8.teacher-portal/1.build.api/Dockerfile` |
| 8 | ruoyu.admin.api | `scripts/9.admin-portal/1.build/Dockerfile` |
| 9 | ruoyu.user.api | `scripts/10.user-portal/1.build.api/Dockerfile` |

#### Web 前端
| 序号 | 服务名称 | Dockerfile 路径 |
|------|---------|----------------|
| 1 | ruoyu.teacher.web | `scripts/8.teacher-portal/2.build.web/Dockerfile` |
| 2 | ruoyu.user.web | `scripts/10.user-portal/2.build.web/Dockerfile` |

### 命令

```bash
# 使用 scripts/ 目录下的 build.sh 脚本
for dir in scripts/*/1.build*/; do
    if [ -f "$dir/build.sh" ]; then
        "$dir/build.sh"
    fi
done
```

### 失败标准
- Docker 构建失败
- Docker 镜像无法生成

### 注意事项
- 此检查需要 Docker 环境
- 如无 Docker，可跳过此检查（使用 `--skip-docker` 参数）

---

## 阶段4：端到端测试

### 目标
确保核心业务流程端到端正常工作。

### 验证内容

#### E2E 测试场景
| 序号 | 测试名称 | 测试文件 | 说明 |
|------|---------|---------|------|
| 1 | 手动指派错题 | `run_test1.sh` | 核心业务流程 |
| 2 | 教师驳回调错题 | `run_test2.py` | 审核流程 |
| 3 | 多图错题上传 | - | 多图处理 |
| 4 | 多学科教师 | `run-multi-subject-test.py` | 多角色场景 |

### 命令

```bash
# 启动测试服务
cd .testcode && ./start-all.sh

# 等待服务启动
sleep 30

# 运行 E2E 测试
./run_test1.sh
./run_test2.py
```

### 失败标准
- 任何 E2E 测试失败
- 服务启动失败

### 注意事项
- E2E 测试需要所有后端服务运行
- 测试时间较长，建议在 CI/CD 环境运行
- **默认跳过此检查**，使用 `--include-e2e` 参数启用

---

## 可选检查

### 代码格式检查

#### 后端 (.NET)
建议添加 `.editorconfig` 和 `.globalconfig` 配置，并运行：

```bash
dotnet format --verify-no-changes
```

#### 前端 (Vue/TypeScript)
建议添加 ESLint 配置：

```bash
cd admin_portal/frontend && npm run lint
cd user_portal/frontend && npm run lint
cd teacher_portal/frontend && npm run lint
```

### 依赖安全检查

```bash
# 检查 NuGet 包漏洞
dotnet list package --vulnerable

# 检查 npm 包漏洞
cd admin_portal/frontend && npm audit
```

---

## 快速失败机制

### 机制说明
- 检查按阶段顺序执行
- 任何阶段失败立即终止
- 失败时显示清晰的错误信息
- 提供修复建议

### 错误输出格式

```
==========================================
❌ PRE-COMMIT CHECK FAILED
==========================================

阶段: [阶段名称]
项目: [失败的项目名称]
错误: [错误描述]

修复建议:
1. [建议1]
2. [建议2]

==========================================
```

---

## 使用方法

### 基本用法

```bash
# 运行所有检查
./scripts/pre-commit.sh

# 跳过 Docker 构建
./scripts/pre-commit.sh --skip-docker

# 包含 E2E 测试
./scripts/pre-commit.sh --include-e2e

# 跳过测试（仅编译）
./scripts/pre-commit.sh --skip-tests

# 查看帮助
./scripts/pre-commit.sh --help
```

### 在 Git Hook 中使用

```bash
# 安装 Git Hook
cp scripts/pre-commit.sh .git/hooks/pre-commit
chmod +x .git/hooks/pre-commit
```

### CI/CD 集成

```bash
# 在 CI/CD 环境中运行完整检查
./scripts/pre-commit.sh --include-e2e
```

---

## 维护

### 更新检查项目
当添加新服务或新测试时，需更新：
1. 本文档的检查列表
2. `scripts/pre-commit.sh` 脚本

### 检查频率
- **每次提交前**：建议运行
- **CI/CD**：强制运行完整检查
- **E2E 测试**：建议在主要版本发布前运行

---

## 附录

### 相关文档
- [测试文档入口](../testing/README.md)
- [部署规格文档](../deployment.md)
- [系统架构文档](../architecture.md)

### 相关脚本
- `scripts/verify.sh` - 本地代码验证
- `scripts/verify.ps1` - Windows 本地代码验证
- `coverage.sh` - 代码覆盖率测试
- `coverage.ps1` - Windows 代码覆盖率测试
