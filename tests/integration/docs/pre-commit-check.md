# 提交前检查规格 (Pre-Commit Check Specification)

本文档定义了代码提交前必须通过的检查项目，确保代码质量和系统稳定性。

## 目录

- [概述](#概述)
- [检查阶段](#检查阶段)
- [阶段0：文档治理检查](#阶段0文档治理检查)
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
阶段0: 文档治理检查
  │
  ├─ 失败? ─┬─ 是 ─→ 终止提交
  │          │
  │          └─ 否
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

## 阶段0：文档治理检查

### 目标

在代码编译前快速阻止新增失效链接、项目文档入口缺失、Context/ADR 结构错误、已解决待决事项和新增历史六件套。

### 命令

```bash
python3 tests/documentation/check_docs.py
python3 tests/documentation/test_check_docs.py

# 通过统一入口只运行阶段 0
./tests/integration/scripts/pre-commit.sh --docs-only
```

历史失效链接和六件套使用精确基线。修复历史问题后必须同步收紧
[`baseline.json`](../../documentation/baseline.json)，新增问题不得写入基线。
完整说明见[文档治理检查入口](../../documentation/README.md)。

### 失败标准

- 新增失效相对链接；
- 历史链接已修复但基线未更新；
- `PROJECT.md` 数量、项目路径或正式项目文档入口不一致；
- `CONTEXT-MAP.md` 引用失效或 ADR 编号重复；
- 出现 `HumanReview.md`，或 pending decision 缺少有效待决状态；
- 新增、恢复或迁移六件套后未同步更新基线。

---

## 阶段1：代码编译验证

### 目标
确保所有项目代码能够成功编译。

### 验证内容

#### 后端 (.NET) 项目
所有解决方案必须编译成功：

| 序号 | 解决方案路径 | 说明 |
|------|-------------|------|
| 1 | `src/services/QuantumZhou.Identity/backend/QuantumZhou.Identity.sln` | 身份认证服务 |
| 2 | `src/services/ruoyu.student/src/Ruoyu.Study.Student.sln` | 学生服务 |
| 3 | `src/services/ruoyu.mistake/src/Ruoyu.Study.Mistake.sln` | 错题服务 |
| 4 | `src/services/ruoyu.questionBank/src/Ruoyu.Study.QuestionBank.sln` | 题库服务 |
| 5 | `src/services/ruoyu.homework/src/Ruoyu.Study.Homework.sln` | 作业服务 |
| 6 | `src/services/ruoyu.vocabulary/src/Ruoyu.Study.Vocabulary.sln` | 词汇服务 |
| 7 | `src/services/ruoyu.doclibrary/src/Ruoyu.Study.DocLibrary.sln` | 文档检索服务 |
| 8 | `src/admin_portal/backend/AdminPortal.sln` | 管理门户 |
| 9 | `src/user_portal/backend/UserPortal.sln` | 用户门户 |
| 10 | `src/teacher_portal/backend/TeacherPortal.sln` | 教师门户 |

#### 前端 (Vue/TypeScript) 项目
| 序号 | 项目路径 | 说明 |
|------|---------|------|
| 1 | `admin_portal/frontend/` | 管理门户前端 |
| 2 | `user_portal/frontend/` | 用户门户前端 |
| 3 | `teacher_portal/frontend/` | 教师门户前端 |

### 命令

```bash
# 后端编译
for sln in backend/*/src/*.sln backend/*/backend/*.sln admin_portal/backend/*.sln user_portal/backend/*.sln teacher_portal/backend/*.sln; do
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

## 阶段2：单元测试和集成测试

### 目标
确保所有单元测试和集成测试通过。

### 测试分类

#### 单元测试
- **定义**：测试单个类或函数，使用 Mock 依赖，不依赖外部系统
- **特点**：运行快速、独立、可重复
- **要求**：必须 100% 可在本地环境运行

#### 集成测试
- **定义**：测试多个组件的集成，可能依赖外部服务（数据库、gRPC、OSS）
- **特点**：可能需要特殊环境，运行时间较长
- **注意**：可使用 `--skip-integration` 跳过

### 验证内容

#### 单元测试项目
| 序号 | 测试项目路径 | 说明 |
|------|-------------|------|
| 1 | `admin_portal/test/Admin.WebApi.Tests/` | 管理门户测试 |
| 2 | `src/services/QuantumZhou.Identity/test/QuantumZhou.Identity.Tests/` | 身份认证单元测试 |
| 3 | `src/ruoyu.common/test/` | 公共库测试 |
| 4 | `src/services/ruoyu.mistake/test/` | 错题服务测试 |
| 5 | `src/services/ruoyu.questionBank/test/` | 题库服务测试 |
| 6 | `src/services/ruoyu.student/test/` | 学生服务测试 |
| 7 | `src/services/ruoyu.vocabulary/test/` | 词汇服务测试 |
| 8 | `src/services/ruoyu.homework/test/` | 作业服务测试 |
| 9 | `teacher_portal/test/TeacherWebApi.Tests/` | 教师门户测试 |

#### 集成测试项目
| 序号 | 测试项目路径 | 说明 |
|------|-------------|------|
| 1 | `src/services/QuantumZhou.Identity/test/integration/` | 身份认证集成测试 |
| 2 | `user_portal/test/WebApi.Tests/` | 用户门户集成测试 |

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
| 2 | 教师退回调错题 | `run_test2.py` | 审核流程 |
| 3 | 多图错题上传 | - | 多图处理 |
| 4 | 多学科教师 | `run-multi-subject-test.py` | 多角色场景 |

### 命令

```bash
# 一键运行 E2E（构建→启动→测试→清理）
./tests/integration/scripts/run-e2e.sh

# 或分步操作：
./tests/integration/scripts/start-all.sh
# 运行测试...
python3 tests/integration/e2e/01-manual-assignment.py
./tests/integration/scripts/stop-all.sh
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
./tests/integration/scripts/pre-commit.sh

# 跳过 Docker 构建
./tests/integration/scripts/pre-commit.sh --skip-docker

# 仅文档治理检查
./tests/integration/scripts/pre-commit.sh --docs-only

# 跳过测试（仅编译）
./tests/integration/scripts/pre-commit.sh --skip-tests

# 查看帮助
./tests/integration/scripts/pre-commit.sh --help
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
- [测试文档入口](./README.md)
- [测试策略](./testing-strategy.md)
- [远程部署与集成测试文档](../../../docs/deploy-test/README.md)
- [平台级文档入口](../../../docs/README.md)

### 相关脚本
- `scripts/verify.sh` - 本地代码验证
- `scripts/verify.ps1` - Windows 本地代码验证
- `tests/integration/scripts/pre-commit.sh` - 提交前检查（位于本目录同级）
- `tests/integration/scripts/pre-commit.sh` - 跨平台（Mac/Linux）

---

## 检查报告格式要求

### 总体要求
每次运行完整代码库检查时，必须按照以下格式输出报告，包含以下动作：

1. **编译结果**
2. **Docker 构建检查**
3. **单元测试结果**
4. **集成测试结果**
5. **E2E 测试结果**

### 报告格式

```markdown
## 📊 检查报告

### 检查概要
| 检查项 | 状态 |
|--------|------|
| 后端编译 | ✅ 成功 |
| 前端编译 | ⚠️ 部分通过 |
| 单元测试 | ⚠️ 部分通过 |
| 集成测试 | ⚠️ 部分通过 |
| Docker 构建 | ⏭️ 跳过 |
| E2E 测试 | ⏭️ 跳过 |

---

### 1. 编译结果
**后端编译：**
- ✅ QuantumZhou.Identity
- ✅ Ruoyu.Student
- ✅ ... (全部项目列表)

**前端编译：**
- ✅ Admin Portal
- ⚠️ User Portal (Node 版本不满足要求)
- ⚠️ Teacher Portal (Node 版本不满足要求)

---

### 2. Docker 构建检查
**状态：** ⏭️ 跳过
**说明：** 使用 --skip-docker 跳过

---

### 3. 单元测试结果
| 测试项目 | 结果 | 通过/总数 |
|----------|------|-----------|
| QuantumZhou.Identity.Tests | ✅ 成功 | 130/135 |
| Ruoyu.Student.Domain.Tests | ✅ 成功 | 全部通过 |
| ... | ... | ... |

---

### 4. 集成测试结果
| 测试项目 | 结果 | 通过/总数 |
|----------|------|-----------|
| QuantumZhou.Identity.IntegrationTests | ❌ 失败 | 0/5 |
| User Portal WebApi.Tests | ❌ 失败 | 8/16 |

---

### 5. E2E 测试结果
**状态：** ⏭️ 跳过

---

### 需要修复的问题
1. [问题描述]
   - 建议：[修复建议]
   - 相关文件：[文件路径]

---

### 总结
**总体状态：** ⚠️ 部分通过
**建议：** [下一步行动建议]
```

### 状态符号定义
- ✅ 成功：该检查项完全通过
- ❌ 失败：该检查项有严重问题，必须修复
- ⚠️ 部分通过：该检查项有警告或部分问题
- ⏭️ 跳过：该检查项被跳过

### 报告使用场景
1. **提交前检查：** 开发者运行检查后生成报告
2. **CI/CD 输出：** CI/CD 环境运行完整检查后的报告
3. **代码审查：** PR 时附带上检查报告

### 报告保存位置
- 开发者本地：临时输出，不保存
- CI/CD：保存为 artifacts，文件名为 `check-report-YYYY-MM-DD-HH-MM-SS.md`
- PR 评论：作为 PR 评论发布
