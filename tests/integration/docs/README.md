# 测试指南

## 目录结构

```
tests/integration/                          # 集成测试基础设施
├── docs/                        # 文档
│   ├── README.md                # 本文件（测试指南入口）
│   ├── testing-strategy.md      # 测试策略（层级、覆盖、工具、CI/CD）
│   ├── ai-integration-test-guide.md  # AI 集成测试自动化指南
│   ├── pre-commit-check.md      # 提交前检查规格（4 阶段检查）
│   └── e2e/                     # E2E 测试场景文档
│       ├── 01-manual-assignment.md
│       ├── 02-mistake-rejection.md
│       ├── 03-multi-image-mistake.md
│       ├── 04-multi-subject-teacher.md
│       └── 07-docretrieval-jwks-auth.md
├── e2e/                         # E2E 测试脚本（Python）
│   ├── lib/                     # 公共工具模块
│   │   ├── __init__.py
│   │   └── test_helpers.py      # 通用函数（登录、上传、审核、DB查询等）
│   ├── setup-test-data.py       # 测试数据设置
│   ├── 01-manual-assignment.py  # 管理员手动分配 + 教师审核
│   ├── 02-mistake-rejection.py  # 教师驳回错题
│   ├── 03-multi-image-mistake.py  # 多图上传 → 单错题项
│   └── 04-multi-subject-teacher.py  # 多学科教师筛选
├── fixtures/                    # 测试固定数据（图片等）
│   ├── test_image.png
│   ├── test_image_1.png
│   ├── test_image_2.png
│   └── test_image_3.png
├── scripts/                     # 运维脚本
│   ├── start-all.sh             # 启动全部 7 个服务（含健康检查）
│   ├── stop-all.sh              # 停止全部服务
│   ├── run-e2e.sh               # 一键运行 E2E（构建→启动→测试→清理）
│   ├── run-integration-tests.sh # 兼容入口（转发到 run-e2e.sh）
│   ├── start-integration-env.sh # 仅启动 Mock 环境（MockS3 + MockIdentity）
│   ├── stop-integration-env.sh  # 停止 Mock 环境
│   ├── pre-commit.sh            # 提交前检查（编译+测试+Docker+E2E）
│   ├── docker-check.sh          # Dockerfile 语法检查
│   └── ops/                     # 运维工具
│       └── cleanup-legacy-data.sh  # 遗留数据清理
├── src/                         # 测试基础设施
│   ├── Ruoyu.Study.MockS3Server/   # S3 模拟服务
│   ├── Ruoyu.Study.MockIdentity/   # JWT 签发模拟服务
│   └── Ruoyu.Study.TestInfrastructure/  # 测试基础设施（LocalFileOssService）
├── Ruoyu.Study.IntegrationTests.sln  # 统一解决方案（Mock + E2E 所需真实服务）
└── .gitignore
```

> **目录说明**：`tests/integration/` 目录作为集成测试基础设施的定位。

## Mock 化重构说明

E2E 测试基础设施正在进行 Mock 化重构，主要变更如下：

| 变更项 | 变更前 | 变更后 |
|--------|--------|--------|
| 目录名 | `testcode/` | `tests/integration/`（已完成） |
| MockDbServer | 端口 5544，提供 HTTP SQL 执行接口 | **删除**，由 SQLite InMemory（`SqliteTestBase`）或 gRPC 接口查询替代 |
| Identity 依赖 | E2E 测试依赖真实 Identity 服务 | 使用 **MockIdentity**（`TestJwtHelper` 签发固定 RSA 密钥 JWT） |
| S3 存储 | MockS3Server（端口 8333） | 保留 **MockS3Server**，E2E 测试继续使用 |
| DB 查询方式 | `psql_*` 函数直连 PostgreSQL / `mockdb_*` 函数调用 MockDbServer | `psql_*` 函数替换为 gRPC 接口查询，`mockdb_*` 函数移除 |

### 影响范围

- `e2e/lib/test_helpers.py`：`mockdb_*` 系列函数（`mockdb_list`、`mockdb_get`、`mockdb_reset`、`_mockdb_exec`）将被移除；`psql_student`/`psql_mistake` 将替换为 gRPC 接口查询
- `src/Ruoyu.Study.MockDbServer/`：整个项目将被删除
- `SERVICES["mock_db"]` 配置项将被移除
- `USE_MOCK_DB` 环境变量将被移除

## 本地环境要求

运行 E2E 测试前，确保本地已安装：

| 依赖 | 版本 | 验证命令 | 说明 |
|------|------|---------|------|
| .NET SDK | 8.0+ | `dotnet --version` | 必需 |
| Node.js | 20.19+ | `node --version` | 必需 |
| Python 3 | 3.8+ | `python3 --version` | 必需（含内置 sqlite3 模块） |
| grpcurl | 1.9+ | `grpcurl --version` | 必需 |
| npm | 9+ | `npm --version` | 必需 |
| Bash | 4+ | `bash --version` | Mac 自带；Windows 需 Git Bash 或 WSL |

### 跨平台支持

E2E 测试支持 **macOS** 和 **Windows** 两种环境：

| 平台 | 执行方式 | 说明 |
|------|---------|------|
| macOS | Terminal 直接运行 | 原生支持所有命令 |
| Windows | Git Bash 或 WSL | 推荐 WSL 以获得最佳兼容性；Git Bash 也可用 |

**无需安装的外部工具**：
- ~~PostgreSQL~~ — 已移除依赖，所有服务使用 SQLite
- ~~sqlite3 CLI~~ — 使用 Python 内置 `sqlite3` 模块，无需额外安装
- ~~psql~~ — 已移除依赖

### Mock 环境（无需外部依赖）

使用 `start-integration-env.sh` 启动的 Mock 环境仅需：

| 依赖 | 版本 | 验证命令 |
|------|------|---------|
| .NET SDK | 8.0+ | `dotnet --version` |
| Python 3 | 3.8+ | `python3 --version` |

无需 PostgreSQL、MinIO、Identity Server。详见 [AI 集成测试指南](./ai-integration-test-guide.md)。

### 数据库说明

E2E 测试**不依赖 PostgreSQL**，所有服务使用 SQLite（通过 `ASPNETCORE_ENVIRONMENT=Testing` 激活 `appsettings.Testing.json`）：

| 服务 | 测试数据库路径 | 说明 |
|------|---------------|------|
| Student | `src/services/ruoyu.student/src/Host/data/student.db` | SQLite，启动时 EnsureCreated 自动建表 |
| Mistake | `src/services/ruoyu.mistake/src/Host/data/mistake.db` | SQLite，启动时 EnsureCreated 自动建表 |
| AdminPortal | `src/admin_portal/backend/Admin.WebApi/data/admin.db` | SQLite，启动时 EnsureCreated 自动建表 |
| TeacherPortal | `src/teacher_portal/backend/TeacherWebApi/data/sqlite/ruoyu_teacher.db` | SQLite（默认即 SQLite） |

**SQLite 路径使用相对路径**（如 `Data Source=data/student.db`），基准目录为服务启动时的工作目录（即各服务的 `Host/` 目录）。`start-all.sh` 在启动每个服务前会 `cd` 到对应目录，确保相对路径正确解析。跨平台兼容（`/` 分隔符在 Windows 上也能被 SQLite 正确识别）。

业务系统的 PostgreSQL 数据库完全不被测试触碰，零数据风险。

### 环境变量

E2E 测试不需要配置任何数据库连接参数。`start-all.sh` 会自动：
1. 设置 `ASPNETCORE_ENVIRONMENT=Testing` 让服务读取 `appsettings.Testing.json`（Student/Mistake/AdminPortal）
2. 启动前创建 SQLite 目录并清理旧的 `.db` 文件（确保干净状态）
3. TeacherPortal 默认使用 SQLite（appsettings.json 已配置），无需 Testing 环境

## 快速开始

### 一键运行 E2E 测试（推荐）

```bash
# 构建并启动全部服务 → 运行全部 E2E 测试 → 自动清理
./tests/integration/scripts/run-e2e.sh

# 仅运行指定测试（按编号）
./tests/integration/scripts/run-e2e.sh 01 03

# 跳过构建（已构建过）
./tests/integration/scripts/run-e2e.sh --no-build

# 测试后保留环境（调试用）
./tests/integration/scripts/run-e2e.sh --keep-env
```

### 分步操作

#### 第一步：构建统一解决方案

```bash
dotnet build tests/integration/Ruoyu.Study.IntegrationTests.sln --configuration Release
```

该解决方案包含 E2E 测试所需的全部 8 个项目：3 个 Mock 基础设施 + 5 个真实服务 Host。

#### 第二步：启动所有服务

```bash
./tests/integration/scripts/start-all.sh --no-build
```

这会启动 7 个服务（后台运行），使用健康检查轮询替代固定 sleep，全部就绪后输出汇总。

验证服务是否启动：

```bash
# 快速检查所有端口
for port in 8333 5020 5003 5004 5005 5007 5021; do
  echo -n "Port $port: "
  curl -s -o /dev/null -w "%{http_code}" http://localhost:$port && echo ""
done
```

#### 第三步：运行 E2E 测试

```bash
# 管理员手动分配错题 + 教师审核通过
python3 tests/integration/e2e/01-manual-assignment.py

# 教师驳回错题
python3 tests/integration/e2e/02-mistake-rejection.py

# 多图上传 → 单错题项
python3 tests/integration/e2e/03-multi-image-mistake.py

# 多学科教师筛选
python3 tests/integration/e2e/04-multi-subject-teacher.py
```

每个测试脚本会自动清理数据，可以重复运行。

#### 第四步：停止服务

```bash
./tests/integration/scripts/stop-all.sh
```

## 运行单元测试（提交前检查）

> 详细的检查阶段、报告格式等请参考 [pre-commit-check.md](./pre-commit-check.md)。

```bash
# 仅编译 + 单元测试（快速，约 2 分钟）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# 编译 + 单元测试 + 前端构建（约 3 分钟）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e

# 完整检查（编译 + 测试 + Docker + E2E，需要 Docker 环境）
./tests/integration/scripts/pre-commit.sh
```

## 测试账号

| 角色 | 登录方式 | 用户名/手机 | 密码/验证码 |
|------|---------|------------|------------|
| 管理员 | 用户名密码 | `admin` | `admin123` |
| 学生 | 手机验证码 | `13800001111` | `123456` |
| 教师 | 手机验证码 | `13800002222` | `123456` |

测试环境验证码固定为 `123456`，无需实际发送短信。

## 服务端口

| 服务 | 端口 | 说明 |
|------|------|------|
| Mock S3 | 8333 | 模拟 S3 对象存储 |
| MockIdentity | 5020 | JWT 签发 + JWKS 端点（替代真实 Identity） |
| User Portal | 5003 | 用户门户 |
| Teacher Portal | 5004 | 教师门户 |
| Student | 5005 | 学生服务 (gRPC) |
| Mistake (gRPC) | 5006 | 错题服务 |
| Mistake (HTTP) | 5007 | 错题管理端 |
| Admin Portal | 5021 | 管理门户 |

## E2E 公共工具模块

所有 E2E 脚本共享 `e2e/lib/test_helpers.py`，提供以下功能：

### 认证相关

E2E 测试的认证流程：

1. **管理员登录**：`admin_login()` 直接调用 MockIdentity `/api/auth/login`，返回 JWT token（`accessToken` 字段）
2. **学生/教师登录**：`sms_login(phone, role)` 直接调用 MockIdentity `/api/auth/sms-login`，返回 JWT token（`accessToken` 字段）
3. **JWT 验证**：UserPortal/TeacherPortal 的 `IdentityService:Authority` 配置指向 MockIdentity（5020），JwtBearer 中间件从 MockIdentity 的 `/.well-known/openid-configuration` 自动发现 JWKS 端点

MockIdentity 签发的 JWT：
- Issuer: `QuantumZhou.Identity`（与真实 Identity 一致，被 UserPortal/TeacherPortal 接受）
- Audience: `QuantumZhou.microservices`（与真实 Identity 一致）
- 签名: RSA 2048，JWKS 端点 `/.well-known/jwks.json`
- OIDC 发现端点: `/.well-known/openid-configuration`

| 函数 | 说明 |
|------|------|
| `admin_login()` | 管理员登录，返回 JWT token |
| `sms_login(phone, role)` | 手机验证码登录（直接调用 MockIdentity），返回 JWT token |
| `get_user_by_phone(headers, phone)` | 通过手机号查找用户 |
| `create_phone_user(headers, phone, ...)` | 创建手机号用户 |

### 业务操作

| 函数 | 说明 |
|------|------|
| `get_or_create_student(user_id)` | 获取或创建学生实体 |
| `register_teacher(user_id, ...)` | 注册教师（自动更新科目） |
| `upload_image(token, student_id, fixture)` | 上传测试图片，返回 record_id |
| `assign_mistake(record_id, ...)` | 管理员分配错题 |
| `review_mistake(token, item_id, status, comment)` | 教师审核错题（2=确认, 3=驳回） |
| `complete_review(token, upload_id)` | 完成审核（仅审核通过时调用） |
| `get_review_detail(token, upload_id)` | 获取审核详情 |
| `get_pending_reviews(token, ...)` | 获取待审核列表 |

### 数据清理

| 函数 | 说明 |
|------|------|
| `clean_db()` | 清理 SQLite 测试数据库中的数据（通过 sqlite3 命令） |
| `clean_oss()` | 清理 MockS3 中的测试文件 |
| `clean_all()` | 清理数据库 + OSS |

### 数据库查询

E2E 测试通过 gRPC/HTTP 接口查询服务状态，不直接访问数据库。如需调试，可手动用 sqlite3 查询：

```bash
sqlite3 src/services/ruoyu.student/src/Host/data/student.db "SELECT * FROM image_upload_record;"
sqlite3 src/services/ruoyu.mistake/src/Host/data/mistake.db "SELECT * FROM mistake_item;"
```

### 测试结果

| 类/方法 | 说明 |
|---------|------|
| `TestResult` | 测试结果收集器 |
| `t.check(name, actual, expected)` | 断言并记录结果 |
| `t.summary()` | 输出汇总报告 |

## 业务逻辑要点（写测试时必须知道）

### 审核通过流程
1. 管理员分配错题 → `assign_mistake()` → 错题状态变为 PendingReview(1)
2. 教师审核确认 → `review_mistake(status=2)` → 错题状态变为 Confirmed(2)
3. 完成审核 → `complete_review()` → 触发图片迁移 + 删除上传记录

### 审核驳回流程
1. 管理员分配错题 → `assign_mistake()` → 错题状态变为 PendingReview(1)
2. 教师审核驳回 → `review_mistake(status=3)` → **自动删除错题 + 退回上传记录**
3. **不需要**调用 `complete_review()`（驳回时已自动处理）

### 上传记录状态码

| 状态值 | 含义 |
|--------|------|
| 1 | 待上传 |
| 2 | 上传中 |
| 3 | 已上传 |
| 4 | 已处理 |
| 5 | 已退回（驳回后） |

### 错题审核状态码

| 状态值 | 含义 |
|--------|------|
| 0 | 未指定 |
| 1 | 待审核 |
| 2 | 已确认 |
| 3 | 已驳回 |

### 图片上传注意事项

- 同一张图片不能重复上传（有指纹检测）
- 使用 `fixtures` 目录下的不同图片：`test_image.png`, `test_image_1.png`, `test_image_2.png`, `test_image_3.png`
- 连续上传时建议间隔 2 秒

## 单元测试项目

| 项目 | 测试数 |
|------|--------|
| Admin.WebApi.Tests | 待验证 |
| WebApi.Tests (user_portal) | 待验证 |
| TeacherWebApi.Tests | 待验证 |
| QuantumZhou.Identity.Tests | 253 |
| QuantumZhou.Identity.Client.Tests | 26（含 JWKS 认证管线 UT） |
| Ruoyu.Study.Common.Tests | 待验证 |
| Ruoyu.Study.Student.Domain.Tests | 待验证 |
| Ruoyu.Study.Mistake.Domain.Tests | 待验证 |
| Ruoyu.Study.Mistake.Service.Tests | 待验证 |
| Ruoyu.Study.Homework.Domain.Tests | 待验证 |
| Ruoyu.Study.Homework.Service.Tests | 待验证 |
| Ruoyu.Study.Vocabulary.Domain.Tests | 待验证 |
| Ruoyu.Study.Vocabulary.Service.Tests | 待验证 |
| QuestionBank.Test | 待验证 |
| Ruoyu.Study.DocRetrieval.Tests | 119 |

> **测试数说明**：精确测试数以 `dotnet test` 实际执行结果为准。本轮已验证 Identity.Tests（253）、Identity.Client.Tests（26，含新增 JWKS 认证管线 UT）、DocRetrieval.Tests（119）全部通过。其余项目上一轮 UT 扩充后已验证通过，精确数以实际执行为准。

### DocRetrieval JWKS 认证 UT 覆盖说明

DocRetrieval 服务的 JWT Bearer 认证管线（`AddIdentityClient` 注册的 `JwksFetcher` + `OnMessageReceived` 事件）原本仅有 E2E 文档 [07-docretrieval-jwks-auth.md](./e2e/07-docretrieval-jwks-auth.md) 描述，无 UT 覆盖。本轮补充 UT，验证以下场景：

- 无 token 访问受保护端点 → 401
- 有效 JWT（由与 JWKS 端点匹配的 RSA 密钥签名）→ 200
- 无效 token / 错误密钥签名 / 过期 token / 错误 Issuer/Audience → 401

UT 位于 `QuantumZhou.Identity.Client.Tests` 项目（`JwksAuthPipelineTests`），因为认证管线由 `AddIdentityClient` 配置，是 Identity Client SDK 的共享基础设施，DocRetrieval 及所有使用该 SDK 的服务共享同一认证行为。通过 `TestServer` + 可注入 `HttpClient` 的 `JwksFetcher` 实现，Mock JWKS 端点返回固定 RSA 公钥，无需启动真实 Identity 服务或 DocRetrieval 服务。

## 共享测试基础设施

`Ruoyu.Study.Testing` 项目集中管理跨服务重复的测试工具类，各服务测试项目引用此项目即可使用：

| 工具类 | 用途 |
|--------|------|
| `GrpcMockHelper` | gRPC 客户端 Mock 辅助方法 |
| `TestServerCallContextHelper` | 构造 gRPC `ServerCallContext` 的测试替身 |
| `TestJwtHelper` | 用固定 RSA 密钥签发测试用 JWT |
| `TestAuthHandler` | ASP.NET Core 测试认证 Handler |
| `CustomWebApplicationFactory` | 集成测试 WebApplicationFactory 基类 |
| `SqliteTestBase` | SQLite InMemory 测试基类 |

> 详细说明见 [ruoyu.common 测试基础设施文档](../../src/services/ruoyu.common/docs/testing-infrastructure.md)。

## 提交前检查清单

- [ ] 单元测试全部通过：`./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e`
- [ ] 前端构建成功：`cd admin_portal/frontend && npm run build`
- [ ] 如修改核心流程，运行 E2E 测试
- [ ] 代码编译无错误

## 相关文档

- [测试策略](./testing-strategy.md) - 测试层级、覆盖策略、CI/CD 流程
- [AI 集成测试指南](./ai-integration-test-guide.md) - AI Agent 集成测试自动化执行指南
- [提交前检查规格](./pre-commit-check.md) - 4 阶段检查详细规格与报告格式
- E2E 场景文档位于 [`e2e/`](./e2e/) 目录

## 常见问题

### 服务启动失败

```bash
# 检查端口占用
lsof -i :5005

# 停止旧服务
./tests/integration/scripts/stop-all.sh

# 重新启动
./tests/integration/scripts/start-all.sh
```

### 验证码登录失败

确认使用固定验证码 `123456`，检查手机号是否已注册。

### 图片上传失败

检查 Mock S3 服务是否运行：`curl http://localhost:8333`

### E2E 测试返回 None

通常是 JWT token 过长导致 shell 命令解析失败。`test_helpers.py` 已使用 `subprocess.run(cmd_parts)` 方式调用 curl，避免 shell 解析问题。

### 教师看不到待审核错题

检查教师科目是否正确：`curl -s http://localhost:5004/api/admin/teachers/{userId}/subjects -H 'X-Admin-Key: test-admin-key-2026'`

如果科目不对，使用 PUT 接口更新：`curl -X PUT http://localhost:5004/api/admin/teachers/{userId}/subjects -H 'Content-Type: application/json' -H 'X-Admin-Key: test-admin-key-2026' -d '{"subjects":[2,3,4]}'`

---

**最后更新：** 2026-06-18（E2E 测试切换到 SQLite，移除 PostgreSQL 依赖）
