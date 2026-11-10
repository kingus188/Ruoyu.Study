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
- .NET SDK 10.0+
- Docker (用于 Docker 镜像构建)
- bash（macOS/Linux 原生终端；Windows 必须使用 Git Bash 或 WSL，仓库只提供 `pre-commit.sh`，无 PowerShell 版本）
- `python3`（3.9+）、`dotnet`、`node`/`npm`（Node 20.19+）必须在 PATH 中；Docker 仅阶段 3 需要
- Windows 中文环境需设置环境变量 `PYTHONUTF8=1`（否则 Python 按 GBK 解码 UTF-8 文件会导致阶段 0 失败）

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
阶段4: 端到端测试 (可选，需要显式配置测试环境)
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
python3 -m unittest tests.integration.test_pre_commit

# 通过统一入口只运行阶段 0
./tests/integration/scripts/pre-commit.sh --docs-only
```

历史失效链接和六件套使用精确基线。修复历史问题后必须同步收紧
[`baseline.json`](../../documentation/baseline.json)，新增问题不得写入基线。
完整说明见[文档治理检查入口](../../documentation/README.md)。

`tests.integration.test_pre_commit` 在独立临时目录复制真实 runner，以无网络/服务访问的假工具验证 Student 分组、精确筛选、顺序、失败传播和 skip 开关；不执行实际 .NET 构建或性能验收。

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
以下解决方案和项目依次 restore 并编译（与 `pre-commit.sh` 的 `SOLUTIONS` 一致），必须全部成功：

| 序号 | 解决方案 / 项目路径 | 说明 |
|------|-------------|------|
| 1 | `src/services/ruoyu.student/src/Ruoyu.Study.Student.sln` | 学生服务 |
| 2 | `src/services/ruoyu.mistake/src/Ruoyu.Study.Mistake.sln` | 错题服务 |
| 3 | `src/services/ruoyu.homework/src/Ruoyu.Study.Homework.sln` | 作业服务 |
| 4 | `src/user_portal/backend/UserPortal.sln` | 用户门户 |
| 5 | `src/teacher_portal/backend/TeacherPortal.sln` | 教师门户 |
| 6 | `src/assistant_portal/backend/AssistantPortal.sln` | 助教门户 |
| 7 | `tests/integration/Ruoyu.Study.IntegrationTests.sln` | 集成测试（含 Mistake provider 测试） |
| 8 | `src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj` | Common 测试；不在任何解决方案中，单独编译 |
| 9 | `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Ruoyu.Study.MistakeBff.HttpClients.Tests.csproj` | HttpClients 测试；不在任何解决方案中，单独编译 |
| 10 | `src/ruoyu.common/test/Ruoyu.Study.AdminConsole.Shared.Tests/Ruoyu.Study.AdminConsole.Shared.Tests.csproj` | Portal 管理端登录共享库测试（ADR-0030）；不在任何解决方案中，单独编译 |

阶段 2 以 `--no-build` 运行测试，因此每个测试项目都必须由本次阶段 1 编译；全新检出（无 bin/obj）也能直接运行，不会用到残留的旧产物。DocLibrary 已于 ADR-0012 迁出为外部仓库 Doctheca，不再纳入编译。

> Admin Portal 已于 ADR-0010 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)，不再纳入本仓库编译验证；其构建与测试由该仓库自行负责。
>
> QuestionBank 已于 ADR-0011 迁出为外部仓库 [Quaestura](https://github.com/philfanzhou/Quaestura)，不再纳入本仓库编译验证；其构建与测试由该仓库自行负责。

#### 前端 (Vue/TypeScript) 项目
| 序号 | 项目路径 | 说明 |
|------|---------|------|
| 1 | `src/user_portal/frontend/` | 用户门户前端 |
| 2 | `src/teacher_portal/frontend/` | 教师门户前端 |
| 3 | `src/assistant_portal/frontend/` | 助教门户前端 |

### 命令

```bash
# 后端编译
for target in src/services/*/src/*.sln src/user_portal/backend/*.sln src/teacher_portal/backend/*.sln src/assistant_portal/backend/*.sln \
    tests/integration/Ruoyu.Study.IntegrationTests.sln \
    src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj \
    src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Ruoyu.Study.MistakeBff.HttpClients.Tests.csproj \
    src/ruoyu.common/test/Ruoyu.Study.AdminConsole.Shared.Tests/Ruoyu.Study.AdminConsole.Shared.Tests.csproj; do
    dotnet build "$target" --configuration Release
done

# 前端编译
cd src/user_portal/frontend && npm run build
cd src/teacher_portal/frontend && npm run build
cd src/assistant_portal/frontend && npm run build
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
| 1 | `src/ruoyu.common/test/` | 公共库测试 |
| 2 | `src/services/ruoyu.mistake/test/` | 错题服务测试 |
| 3 | `src/services/ruoyu.student/test/` | 学生服务测试 |
| 4 | `src/services/ruoyu.homework/test/` | 作业服务测试 |
| 5 | `teacher_portal/test/TeacherWebApi.Tests/` | 教师门户测试 |

#### Student HTTP 性能进程边界

Student 项目由 `scripts/run_student_tests.py` 顺序启动六个独立 `dotnet test` 进程，均使用本次 Release 构建和 `--no-build`：

1. 普通组：仅按完整 `FullyQualifiedName!=...` 排除下列五个方法；其余已有和未来新增测试自动保留。
2. `Ruoyu.Study.Student.Domain.Tests.VocabularyOverviewPostgresTests.CompleteHttpOverviewWith5000CardsAnd20000LogsHasConstantSqlAndBoundedLatency`
3. `Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.ColdSinglePlanCompleteHttpUnder500ms`
4. `Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.Cold100PlansCompleteHttpUnder500ms`
5. `Ruoyu.Study.Student.Domain.Tests.VocabularyErrorPronePostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards20000LogsAnd15000AttemptsStayUnder500ms`
6. `Ruoyu.Study.Student.Domain.Tests.VocabularyWordListPostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards15000QuestionsStayUnder500ms`

后五组使用精确 `FullyQualifiedName=...`，每组必须有且只有该方法的一次通过记录。runner 校验每次新建的 TRX，拒绝缺失/空报告、错误方法、额外结果或跳过的性能用例；VSTest 的零匹配成功不能通过门禁。普通组也必须产生实际测试记录。任一组失败仍继续记录其余组，最终整体失败；没有自动重试或预热。

六组合计为完整 Student 覆盖，不能把普通组计数单独称为完整结果，也不固定总数。性能日志保留原冷请求及五次暖请求；[Overview](../../../src/services/ruoyu.student/docs/modules/VocabularyLearning/Overview.md)、[PlanStats](../../../src/services/ruoyu.student/docs/modules/VocabularyLearning/PlanStats.md#验证入口) 、[ErrorProne](../../../src/services/ruoyu.student/docs/modules/VocabularyLearning/ErrorProne.md#验证入口) 和 [WordList](../../../src/services/ruoyu.student/docs/modules/VocabularyLearning/WordList.md#verification) 的真实 PG、数据量、HTTP/JSON/SQL 断言及每次500ms要求不变。运行方须为计时组提供隔离的资源窗口；任意外部负载下的确定性延迟不在保证内。首次失败应保留并调查，不能以重复运行覆盖记录。

这些组与真实 Mistake provider 验证均属于常规必跑测试，`--skip-integration` 不省略它们；`--skip-tests` 才省略整个 .NET 测试阶段。

#### 集成测试项目
| 序号 | 测试项目路径 | 说明 |
|------|-------------|------|
| 1 | `user_portal/test/WebApi.Tests/` | 用户门户集成测试 |

### 命令

```bash
dotnet test --configuration Release --verbosity normal

# 仓库根目录：已有本次 Release 构建时，完整 Student 分组验收
python3 tests/integration/scripts/run_student_tests.py Release

# 标准快速入口（包含五个 Student 组及真实 provider）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

### 覆盖率要求（建议）
- 建议覆盖率 >= 70%
- 使用 `dotnet test --collect:"XPlat Code Coverage"` 生成报告（`coverlet.collector` 已随各测试项目引入；仓库未提供独立的覆盖率脚本）

### 失败标准
- 任何测试用例失败
- 测试无法运行

---

## 阶段3：Docker 镜像构建

### Staff console HTTP regression

Before image builds, this stage runs `python3 tests/deployment/test-console-nginx.py`
and `python3 tests/deployment/test-console-nginx-runtime.py`. The latter starts the
nginx runtime image declared by each of the three Portal Dockerfiles with the image
and deployed configs, temporary HTML fixtures, a synthetic local API upstream and random loopback-only ports.
Docker fetches the image if it is not cached; no Portal API or SignaCore is needed.

The HTTP checks cover default-closed console page/API paths, aliases, callback query redaction,
explicit IPv4/IPv6 client networks and spoofed forwarding chains. With test networks explicitly
allowed they cover the console document (GET, HEAD and query strings), redirects, cache/security
headers, ordinary pages/APIs and static assets, and a missing staff console file returning 404
instead of the staff app. A file `alias` in the exact slash-ending
console location passes `nginx -t` but returns 500 on nginx 1.30; runtime requests
must therefore pass too. Only test-owned containers and files are removed.

Run these commands directly for a focused check. The full runner omits runtime
checks with `--skip-docker`, `--docker-check-only`, or unavailable Docker; those runs
do not establish that the console pages work. This fixture does not cover real
frontend bundles, administrator sign-in or a deployed proxy chain.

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
| 5 | ruoyu.teacher.api | `scripts/8.teacher-portal/1.build.api/Dockerfile` |
| 6 | ruoyu.admin.api | `scripts/9.admin-portal/1.build/Dockerfile` |
| 7 | ruoyu.user.api | `scripts/10.user-portal/1.build.api/Dockerfile` |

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
| 1 | Worker 产出并审核通过 | `tests/e2e/cases/01-upload-worker-approve.py` | 核心跨服务流程 |
| 2 | Worker 产出后教师退回 | `tests/e2e/cases/02-upload-worker-reject.py` | OSS 回迁与退回记录 |
| 3 | 多图错题审核 | `tests/e2e/cases/03-multi-image-review.py` | 多图 sourceRegions 与迁移 |
| 4 | 管理端绑定学生账号 | `tests/e2e/cases/04-admin-bind-student.py` | User Portal 管理端（ADR-0030）绑定持久化与 User Portal 关系返回 |

### 命令

```bash
# 生产同构环境 E2E（不会启动/停止容器）
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04：User Web 前的 HTTPS 入口（管理端 /console/）
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 完成 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../../tests/e2e/README.md) 导出受限会话夹具。

### 失败标准
- 任何 E2E 测试失败
- 服务启动失败

### 注意事项
- E2E 测试需要所有后端服务运行
- 测试时间较长，建议在 CI/CD 环境运行
- 未配置 `E2E_BASE_URL` 时默认跳过远程 E2E；配置测试环境地址后由脚本自动执行，或直接运行 `bash tests/e2e/run.sh`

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
cd src/user_portal/frontend && npm run lint
cd src/teacher_portal/frontend && npm run lint
cd src/assistant_portal/frontend && npm run lint
```

### 依赖安全检查

```bash
# 检查 NuGet 包漏洞
dotnet list package --vulnerable

# 检查 npm 包漏洞
cd src/user_portal/frontend && npm audit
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
# 在 CI/CD 环境中运行完整检查（case04 的管理端会话夹具按 tests/e2e/README.md 的导出说明准备；
# 可选 E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt，入口为私有测试 CA 时）
E2E_BASE_URL=http://<test-host> E2E_CONSOLE_URL=https://<user-web-tls-origin> \
E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json \
E2E_STUDENT_PHONE='...' E2E_TEACHER_PHONE='...' \
bash tests/e2e/run.sh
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
- `tests/integration/scripts/pre-commit.sh` - 提交前检查（唯一入口；Windows 需在 Git Bash 或 WSL 中运行）
- `tests/integration/scripts/run_student_tests.py` - Student 分组验收（阶段 2 由 pre-commit 调用）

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
