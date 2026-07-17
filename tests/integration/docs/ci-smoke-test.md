# CI Smoke Test 服务间联调方案

## 背景与目标

CI smoke test 从单纯的 `/health` 端点验证升级为**服务间联调验证**，覆盖 UT 无法覆盖的：
- gRPC 通信链路
- 真实 OSS 迁移
- 真实 DB 状态流转
- BFF → Identity 认证流程
- JWT 签发与验证
- 端到端业务编排（上传 → 自动分类 → 自动建错题 → 教师审核）

长期目标是替代 `tests/integration/` 目录的本地集成测试，让 CI 成为唯一的联调入口。

## 联调深度

| 深度 | 范围 | 验证内容 | 状态 |
|------|------|---------|------|
| 深度1 | BFF 启动 + JWKS | BFF 能启动并从 Identity 获取 JWKS | ✅ 已实施 |
| 深度2 | BFF 认证流程 | SMS 登录 → JWT 签发 → 调用受保护接口 | ✅ 已实施 |
| 深度3 | 端到端业务 | 上传 → 自动分类 → 自动建错题 → 教师审核 + 图片迁移 | ✅ 已实施并验证 |

## 架构

```
┌─────────────────────────────────────────────────────────────┐
│                      CI 环境 (ruoyu-net)                      │
│                                                              │
│  ┌─────────────┐    JWKS    ┌─────────────────────────────┐ │
│  │  ruoyu-     │◄──────────│  ruoyu-teacher-api (BFF)    │ │
│  │  identity   │            │  - IdentityService__Authority│ │
│  │  :5002      │  callback  │  - AppId/AppSecret (Jenkins) │ │
│  │             │◄───────────│  - POST /api/auth/callback   │ │
│  │  SMS_BYPASS │            └──────────┬──────────────────┘ │
│  │  =666666    │                       │ gRPC/HTTP            │
│  │             │            ┌──────────▼──────────────────┐ │
│  │  TEACHER_   │            │  ruoyu-student :5005         │ │
│  │  PORTAL_APP │            │  - ImageClassificationWorker │ │
│  │  _ID/SECRET │            │  - UploadRecord CRUD         │ │
│  └─────────────┘            └──────────┬──────────────────┘ │
│         ▲                              │ DB + OSS             │
│         │ CI smoke test 调用           ▼                      │
│         │                  ┌──────────────────────────────┐ │
│  ┌──────┴──────────┐       │  ruoyu-mistake :5007         │ │
│  │ ci-smoke-test-  │       │  - UploadPollingWorker (60s) │ │
│  │ depth3.sh       │       │  - 自动创建 MistakeItem      │ │
│  │  前置: 回调注册  │       │  - OSS 迁移 uploads/→mistakes/│ │
│  │  1-13: 业务流程  │       │  - 自动删除上传记录          │ │
│  └─────────────────┘       └──────────────────────────────┘ │
└─────────────────────────────────────────────────────────────┘
```

## 深度1：BFF 启动 + JWKS 联调验证

### 前置条件

1. Identity 服务已配置（`start.sh` 中）：
   - `TEACHER_PORTAL_APP_ID=a6eab9bd87404c0ababc910114d11a62`
   - `TEACHER_PORTAL_APP_SECRET=cGzoAwXaP+PahtD3qXYVY75IJiPWtfbt/4SIt+WrKoQ=`
   - `SMS_BYPASS_CODE=666666`
   - `ADMIN_BOOTSTRAP_USERNAME=admin` / `ADMIN_BOOTSTRAP_PASSWORD=Qwer1234`

2. Jenkins Credentials 已配置：
   - `identity-test-app-id`（Secret Text）
   - `identity-test-app-secret`（Secret Text）

3. Teacher Portal `Jenkinsfile-api` Deploy 阶段需注入以下环境变量：
   - `IDENTITY_APP_ID` / `IDENTITY_APP_SECRET`（从 Jenkins Credentials 读取）
   - `ADMIN_API_KEY=ci-admin-key-2026`（硬编码 CI 管理密钥，深度3脚本 Step 5 用 `X-Admin-Key` 头注册教师）

4. Teacher Portal `Jenkinsfile-api` Smoke Test 深度2之前需注册回调 URL：
   - 前置1：`POST /api/auth/callback/register`（Identity，TTL=-1 永不过期，幂等）
   - 回调端点：`http://ruoyu-teacher-api:5004/api/auth/callback`（由 `PortalSsoControllerBase` 基类提供）
   - 目的：Identity 签发 JWT 时通过回调注入 `teacher` 角色；Identity 重启后内存中的回调注册会丢失，因此每次 Smoke Test 都需重新注册

5. Assistant Portal `Jenkinsfile-api` Deploy 阶段需注入以下环境变量：
   - `IDENTITY_APP_ID` / `IDENTITY_APP_SECRET`（从 Jenkins Credentials 读取，与 Teacher Portal 复用）
   - `ADMIN_API_KEY=ci-admin-key-2026`（硬编码 CI 管理密钥，Smoke Test 前置步骤用 `X-Admin-Key` 头注册助教）

6. CI 容器网络（`ruoyu-net`）需包含所有联调依赖容器：
   - `ruoyu-identity` `ruoyu-user-api` `ruoyu-teacher-api` `ruoyu-admin` `ruoyu-assistant-api`
   - `ruoyu-student` `ruoyu-mistake` `ruoyu-seaweedfs`
   - 容器缺失或不在 `ruoyu-net` 时，BFF 的 .NET HttpClient 会缓存 DNS 解析失败结果，需重启 BFF 容器清除缓存

### 验证流程

1. BFF 容器启动时注入 `IDENTITY_APP_ID` 和 `IDENTITY_APP_SECRET`
2. BFF 通过 `IdentityService__Authority=http://ruoyu-identity:5002` 获取 OIDC 发现文档
3. BFF 从 `/.well-known/jwks` 获取 JWKS 公钥
4. Smoke test 验证 BFF `/health` 返回 200

### 覆盖的故障模式

- BFF 启动时 AppId/AppSecret 缺失 → 容器启动失败
- BFF → Identity 网络不通 → JWKS 获取失败
- Identity 中未注册应用 → BFF 调用 Identity 时 401

## 深度2：BFF 认证流程联调

### 验证流程

```bash
# 1. 通过 BFF 发送验证码（BFF 转发到 Identity /api/auth/sms-code）
curl -X POST http://ruoyu-teacher-api:5004/api/auth/send-sms-code \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800002222"}'
# 期望：{"success":true}（Identity 日志记录验证码，CI 用 BypassCode=666666）
# CI 注意：send-sms-code 在 CI 环境会失败（详见下方说明），Jenkinsfile 中降级为 WARNING

# 2. 通过 BFF 用固定验证码登录
TOKEN=$(curl -X POST http://ruoyu-teacher-api:5004/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800002222","code":"666666"}' | jq -r .accessToken)
# 期望：返回 JWT token

# 3. 用 token 调用 BFF 受保护接口
CODE=$(curl -s -o /dev/null -w "%{http_code}" \
  -H "Authorization: Bearer $TOKEN" \
  http://ruoyu-teacher-api:5004/api/mistake/pending-reviews)
# 期望：200（非 401）
```

### 覆盖的故障模式

- BFF → Identity `/api/auth/sms-code` 链路不通（CI 降级为 WARNING，不阻断，详见下方说明）
- BFF → Identity `/api/auth/token` 链路不通（核心验证点）
- JWT 签名验证失败（JWKS 公钥不匹配）
- BFF 角色校验失败（teacher 角色缺失）

### CI 环境 send-sms-code 行为说明

**事实源**：[SmsValidator.cs:49-59](file:///d:/Code/Ruoyu.Study/src/services/QuantumZhou.Identity/backend/Domain/Validators/SmsValidator.cs#L49-L59)、[ServiceCollectionExtensions.cs:164-172](file:///d:/Code/Ruoyu.Study/src/services/QuantumZhou.Identity/backend/Host/ServiceCollectionExtensions.cs#L164-L172)

`SMS_BYPASS_CODE=666666` 的设计语义**只在 `sms-login` 校验阶段生效**，不作用于 `send-sms-code` 端点：

| 端点 | CI 行为 | 原因 |
|------|---------|------|
| `POST /api/auth/send-sms-code` | 失败（WARNING，不阻断） | CI 容器默认 Production 环境，注册 `ThrowingSmsSender` 故意抛异常；`send-sms-code` 端点强制调用 `ISmsSender.SendAsync`，无 bypass 短路 |
| `POST /api/auth/sms-login` (code=666666) | 成功 | `BypassCode` 在校验阶段直接通过，无需实际发送的验证码 |

Jenkinsfile-api 中 `send-sms-code` 失败降级为 WARNING：记录响应内容，但**不调用 `exit 1`**，后续 `sms-login` 用 `666666` 继续验证。这样既保留了"BFF→Identity `/api/auth/sms-code` 链路可达"的网络联通性验证（HTTP 调用本身能完成），又不会因 CI 无 SMS 提供商而误报失败。

## 深度3：端到端业务联调

### 设计目标

覆盖 UT 无法覆盖的"真实跨服务编排"：gRPC 通信链路、真实 OSS 图片迁移、跨服务 DB 状态流转。
深度3 完成后，`tests/integration/` 的本地 E2E 测试可废弃，CI 成为唯一联调入口。

### 核心发现：UploadPollingWorker 自动流水线

**关键发现**：Mistake 服务的 `UploadPollingWorker`（每 60s 轮询）会自动：
1. 从 Student 服务获取 `PROCESSING` 状态的上传记录
2. 自动创建 MistakeItem（`Subject=1` 语文, `Grade=7` 初一 — VL 未配置时的默认值）
3. 迁移 OSS 图片（`uploads/` → `mistakes/`）
4. 调用 `RemoveProcessedImagesAsync` **自动删除上传记录**

这意味着：
- **不需要手动分配错题**（Admin Portal `assign` 端点已废弃）
- **不需要手动触发图片迁移**（Admin Portal `legacy-clean` 端点已废弃）
- **上传记录会在处理完成后自动消失**（这是正常行为，不是 bug）
- 测试必须轮询 `/api/admin/mistakes/by-upload/{id}` 而非轮询上传记录状态

### 联调链路（自动流水线）

```
学生上传图片 → Student 自动分类 → Mistake 自动建错题 → 教师审核
     ↓              ↓                    ↓                    ↓
 User Portal    Student              Mistake              Teacher Portal
  (5003)     ImageClassification  UploadPollingWorker     Mistake gRPC
     ↓     Worker (PROCESSING)   (60s 轮询)
     ↓              ↓                    ↓
 Student gRPC    Student DB          Mistake DB
     ↓              ↓                    ↓
    OSS        (自动删除记录)       (自动创建 MistakeItem)
                                          ↓
                                    OSS 迁移 uploads/→mistakes/
```

### 前置条件

| 组件 | 要求 | CI 状态 |
|------|------|---------|
| Identity | 运行 + SMS_BYPASS_CODE=666666 + Teacher Portal app registration | ✅ |
| User Portal API | 运行（端口 5003，ruoyu-net） | ✅ |
| Teacher Portal API | 运行 + IDENTITY_APP_ID/SECRET + ADMIN_API_KEY 非空 | ✅ |
| Admin Portal | 运行（端口 5020，ruoyu-net） | ✅ |
| Student gRPC | 运行（端口 5005） | ✅ |
| Mistake | 运行（端口 5007） | ✅ |
| SeaweedFS | 运行（端口 8333） | ✅ |

**回调注册说明**：Teacher Portal 的 `POST /api/auth/callback` 端点（由 `PortalSsoControllerBase` 基类提供）向 Identity 返回教师角色列表。深度3 脚本的前置步骤会自动注册此回调 URL（`POST /api/auth/callback/register`，TTL=-1 永不过期），确保 Identity 签发 JWT 时能注入 `teacher` 角色。

### 联调步骤（前置 + 13 步）

| 步骤 | 操作 | BFF | HTTP 端点 | 验证点 |
|------|------|-----|-----------|--------|
| 前置 | 注册回调 | Identity | `POST /api/auth/callback/register` | success=true |
| 1 | Admin 登录 | Identity | `POST /api/admin/session/login` | 获取 Cookie |
| 2 | 创建/查找学生 | Identity | `POST /api/admin/users/phone` + Gateway search | 返回 accountId |
| 3 | 创建/查找教师 | Identity | `POST /api/admin/users/phone` + Gateway search | 返回 accountId |
| 4 | 创建学生记录 | Admin Portal | `POST /api/admin/students` | 返回 studentId |
| 5 | 注册教师 | Teacher Portal | `POST /api/admin/teachers/by-user` (X-Admin-Key) | subject=1 |
| 6 | 学生 SMS 登录 | User Portal | `POST /api/auth/sms-login` (code=666666) | 返回 JWT |
| 7 | 上传图片 | User Portal | `POST /api/image/upload-part` → `upload` | 返回 uploadRecordId |
| 8 | 轮询自动建错题 | Admin Portal | `GET /api/admin/mistakes/by-upload/{id}` | MistakeItem 出现 |
| 9 | 验证记录自动删除 | User Portal | `GET /api/upload-record/{id}` | 记录已消失 |
| 10 | 教师 SMS 登录 | Teacher Portal | `POST /api/auth/sms-login` (code=666666) | 返回 JWT |
| 11 | 查看待审核 | Teacher Portal | `GET /api/mistake/pending-reviews` | 列表或降级 |
| 12 | 审核错题 | Teacher Portal | `POST /api/mistake/review-item` (status=2) | 审核成功 |
| 13 | 验证审核结果 | Admin Portal | `GET /api/admin/mistakes/by-upload/{id}` | reviewStatus 更新 |

### 覆盖的故障模式（UT 无法覆盖）

| 故障模式 | 覆盖步骤 | 说明 |
|---------|---------|------|
| BFF → Identity 认证链路 | 1, 6, 10 | 真实 JWT 签发 + JWKS 验证 |
| User Portal → Student gRPC | 7 | 图片上传触发 Student gRPC 调用 |
| Student → OSS 存储 | 7 | 图片写入 SeaweedFS |
| Student ImageClassificationWorker | 8 | 自动分类 PENDING→PROCESSING |
| Mistake UploadPollingWorker → Student | 8 | 轮询 Processing 记录 |
| Mistake UploadPollingWorker → Mistake DB | 8 | 自动创建 MistakeItem |
| Mistake UploadPollingWorker → OSS | 8 | 图片迁移 uploads/→mistakes/ |
| Mistake UploadPollingWorker → Student | 9 | 删除已处理图片+记录 |
| Teacher Portal → Mistake gRPC | 11, 12 | 待审核列表 + 审核操作 |
| Admin Portal → Mistake gRPC | 8, 13 | by-upload 查询 + 状态验证 |
| 跨服务 DB 状态流转 | 8, 9, 13 | 上传记录删除、错题创建、审核状态 |

### 技术决策

1. **全部通过 BFF HTTP API**（不直调 gRPC）— 覆盖更完整链路（BFF→gRPC），不需要 grpcurl
2. **HTTP 调用方式**：`docker run --rm --network ruoyu-net curlimages/curl:latest` — 与深度1+2 一致
3. **图片资源**：用 Python 生成唯一 4x4 PNG（timestamp+PID 作种），避免指纹去重冲突
4. **异步等待**：轮询 `by-upload/{id}` 端点（最多 90s，每 2s 一次）替代固定 sleep
5. **回调注册**：前置步骤自动注册 Teacher Portal 回调（幂等，TTL=-1），确保 JWT 含 teacher 角色
6. **SUBJECT/GRADE 匹配**：使用 `Subject=1`（语文）、`Grade=7`（初一）匹配 UploadPollingWorker 默认值
7. **脚本位置**：`tests/integration/scripts/ci-smoke-test-depth3.sh`

### UploadPollingWorker 默认值（关键）

当 VL（视觉识别）未配置时，`UploadPollingWorker` 创建 MistakeItem 使用：
- `Subject = 1`（语文）
- `Grade = 7`（初一）

教师必须注册匹配的 subject 才能审核。脚本中 `SUBJECT=1` 确保教师科目与自动创建的错题项匹配。

## 实施清单

### 代码修改

- [x] Identity `start.sh` 添加 `TEACHER_PORTAL_APP_ID/SECRET` 环境变量
- [x] teacher_portal `Jenkinsfile-api` 注入 Jenkins Credentials + 扩展 Smoke Test（深度1+2+3）
- [x] assistant_portal `Jenkinsfile-api` 注入 Jenkins Credentials + 扩展 Smoke Test（深度1+2）
- [x] 修复 assistant_portal `Jenkinsfile-api`：send-sms-code 失败降级为 WARNING + `#!/bin/bash` shebang（与 teacher_portal 同样问题，Build 失败在 Depth 2）
- [x] 修复 assistant_portal `Jenkinsfile-api`：注入 `ADMIN_API_KEY=ci-admin-key-2026` + Smoke Test 深度2 之前添加前置步骤（注册回调 URL + 创建助教 Identity 账户 + 注册助教账号），解决 Build #9 `该账号暂无助教权限` 失败
- [x] 创建 `tests/integration/scripts/ci-smoke-test-depth3.sh` 联调脚本
- [x] 深度3 脚本前置步骤：注册 Teacher Portal 回调 URL

### CI 服务器操作

- [x] 在 Jenkins 添加 `identity-test-app-id` 和 `identity-test-app-secret` 凭据（通过 Script Console 完成）
- [x] 触发 teacher-portal-api 重建验证深度1+2+3 全流程（Build #7：深度1通过，深度2 send-sms-code 失败）
- [x] 修复 Jenkinsfile-api：send-sms-code 失败降级为 WARNING，不阻断（CI 容器 Production 环境用 ThrowingSmsSender，BypassCode 只作用于 sms-login 不作用于 send-sms-code）
- [x] 修复 Jenkinsfile-api：sh 块加 `#!/bin/bash` shebang（Jenkins 默认 sh 是 dash，不支持 `${var:0:200}` 子字符串切片语法，Build #8 报 `Bad substitution`）
- [x] Build #9：深度1+2通过，深度3 Step 5 失败（Teacher Portal → Mistake 503 — `ruoyu-mistake` 容器不在 `ruoyu-net`）
- [x] 修复 CI 容器缺失：手动启动 `ruoyu-mistake`、`ruoyu-student`、`ruoyu-user-api` 并加入 `ruoyu-net`
- [x] 手动运行 depth3 脚本验证全流程通过（15 通过, 0 失败, exit 0）
- [x] 修复 Jenkinsfile-api：Deploy 阶段注入 `ADMIN_API_KEY=ci-admin-key-2026`（Build #10 缺失导致 Step 5 返回 503）
- [x] Build #11：深度1+2+3 全流程通过（Build 602s, 15 checks, 0 failures）

### 文档更新

- [x] Identity Deployment.md 补充 CI 测试凭据配置
- [x] teacher_portal Deployment.md 补充 CI/CD 配置
- [x] assistant_portal Deployment.md 补充 CI/CD 配置
- [x] 创建本方案文档
- [x] 更新深度3 反映 UploadPollingWorker 自动流水线

## 与 tests/integration 的关系

| 维度 | tests/integration | CI smoke test |
|------|-------------------|---------------|
| 启动方式 | `dotnet run`（本地进程） | Docker 容器（ruoyu-net） |
| 数据库 | SQLite（零数据风险） | PostgreSQL（业务 DB） |
| Identity | MockIdentity（固定 RSA） | 真实 Identity（BypassCode=666666） |
| 凭据 | `IdentityService__Authority` 绕过 | Jenkins Credentials 注入 |
| 触发 | 手动 `./run-e2e.sh` | Jenkins pollSCM 自动触发 |
| 错题创建 | 手动 assign | UploadPollingWorker 自动 |
| 图片迁移 | 手动 legacy-clean | UploadPollingWorker 自动 |

**演进方向**：深度3 完成后，`tests/integration/` 目录可废弃，CI 成为唯一联调入口。保留 `e2e/` Python 脚本作为 CI 资产。
