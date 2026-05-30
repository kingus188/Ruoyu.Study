# 测试文档入口

本文档是 Ruoyu.Study 项目所有测试的统一入口。本项目支持跨平台本地测试（Mac/Windows/Linux）。

## 目录

- [文档导航](#文档导航)
- [快速开始](#快速开始)
- [提交前检查 (Pre-Commit)](#提交前检查-pre-commit)
- [跨平台测试](#跨平台测试)
- [测试项目列表](#测试项目列表)
- [CI/CD 状态](#cicd-状态)

## 文档导航

### 测试相关文档
- [端到端测试说明](../../../.testcode/e2e-test-manual-assignment.md)
- [端到端测试-错题功能](../../../.testcode/e2e-test-mistake-rejection.md)
- [端到端测试-多图错题](../../../.testcode/e2e-test-multi-image-mistake.md)
- [端到端测试-多学科教师](../../../.testcode/e2e-test-multi-subject-teacher.md)
- [端到端测试-上传错题](../../../.testcode/e2e-test-upload-to-mistake.md)

### 项目特定文档
- [Identity 服务文档](../../backend/QuantumZhou.Identity/README.md)
- [错题服务文档](../../backend/ruoyu.mistake/README.md)
- [题库服务文档](../../backend/ruoyu.questionBank/README.md)
- [管理门户文档](../../admin_portal/docs/api.md)

## 提交前检查 (Pre-Commit)

### 概述
在提交代码前，建议运行 pre-commit 检查脚本，确保代码质量和系统稳定性。

### 检查内容
1. **代码编译验证** - 所有后端和前端项目能够成功编译
2. **单元测试** - 所有单元测试通过
3. **Docker 镜像构建** - 所有 Docker 镜像能够成功构建（需要 Docker 环境）
4. **端到端测试** - 核心业务流程正常工作（可选，默认跳过）

详细规格请参考：[Pre-Commit Check 规格文档](../pre-commit-check.md)

### Mac/Linux 平台

```bash
# 运行完整检查（编译 + 测试 + Docker）
./scripts/pre-commit.sh

# 跳过 Docker 构建（推荐，无 Docker 环境时使用）
./scripts/pre-commit.sh --skip-docker

# 包含 E2E 测试
./scripts/pre-commit.sh --include-e2e

# 仅编译和测试，跳过 Docker
./scripts/pre-commit.sh --skip-docker --skip-tests false

# 查看帮助
./scripts/pre-commit.sh --help
```

### Windows 平台

```powershell
# 运行完整检查（编译 + 测试）
.\scripts\pre-commit.ps1

# 跳过 Docker 构建
.\scripts\pre-commit.ps1 -SkipDocker

# 包含 E2E 测试
.\scripts\pre-commit.ps1 -IncludeE2E

# 查看帮助
.\scripts\pre-commit.ps1 -Help
```

### 安装为 Git Hook

```bash
# Mac/Linux
cp scripts/pre-commit.sh .git/hooks/pre-commit
chmod +x .git/hooks/pre-commit
```

安装后，每次 `git commit` 会自动运行检查。

### 检查流程

```
提交代码
    │
    ▼
阶段1: 代码编译验证
    │ (失败 → 终止提交)
    ▼
阶段2: 单元测试
    │ (失败 → 终止提交)
    ▼
阶段3: Docker 镜像构建
    │ (失败 → 终止提交)
    ▼
阶段4: 端到端测试 (可选)
    │ (失败 → 终止提交)
    ▼
提交成功
```

## 跨平台测试

本项目支持在 Mac、Windows、Linux 三平台本地测试，无需 CI/CD。

### Mac/Linux 平台

```bash
# 方式1：直接用 dotnet 命令（最简单）
dotnet test

# 方式2：一键完整测试 + 覆盖率报告
chmod +x coverage.sh
./coverage.sh

# 生成完查看报告
open coverage/report/index.html
```

### Windows 平台

```powershell
# 方式1：直接用 dotnet 命令（最简单）
dotnet test

# 方式2：一键完整测试 + 覆盖率报告
.\coverage.ps1

# 生成完查看报告
Start coverage\report\index.html
```

## 快速开始

### 运行单元测试

#### .NET 项目测试
```bash
# 运行所有测试
dotnet test

# 运行特定项目测试
cd backend/QuantumZhou.Identity
dotnet test

# 运行特定测试类
dotnet test --filter "FullyQualifiedName~AuditServiceTests"
```

#### 前端测试
```bash
# 管理门户前端
cd admin_portal/frontend
npm install
npm test
```

### 运行端到端测试

#### 启动测试基础设施
```bash
cd /Users/phil/Code/git/Ruoyu.Study/.testcode
./start-all.sh
```

#### 运行测试脚本
```bash
# Python 测试脚本
python3 run_test1.sh
python3 run_test2.py
python3 run-multi-subject-test.py
```

## 测试项目列表

| 项目 | 路径 | 测试类型 | 状态 |
|------|------|----------|------|
| Identity 服务 | backend/QuantumZhou.Identity/test/ | 单元测试、集成测试 | ✅ |
| Common 库 | backend/ruoyu.common/test/ | 单元测试 | ✅ |
| 错题服务 | backend/ruoyu.mistake/test/ | 单元测试 | ✅ |
| 题库服务 | backend/ruoyu.questionBank/test/ | 单元测试 | ✅ |
| 学生服务 | backend/ruoyu.student/test/ | 单元测试 | ✅ |
| 作业服务 | backend/ruoyu.homework/test/ | 单元测试 | ✅ |
| 管理门户 API | admin_portal/test/ | 单元测试 | ✅ |
| 用户门户 API | user_portal/test/ | 单元测试 | ✅ |
| 教师门户 API | teacher_portal/test/ | 单元测试 | ✅ |
| E2E 测试 | .testcode/ | 端到端测试 | 🔄 |

## CI/CD 状态

- GitHub Actions: `.github/workflows/ci.yml`（仅作参考）
- Gitee Go: `.gitee/ci.yml`（可选，需在 Gitee 平台启用）

本地测试优先使用 `coverage.sh` (Mac/Linux) 或 `coverage.ps1` (Windows)。

推荐使用 `pre-commit.sh` / `pre-commit.ps1` 进行提交前检查。
