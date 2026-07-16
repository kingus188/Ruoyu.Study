# CI Smoke Test 服务间联调方案

## 背景与目标

CI smoke test 从单纯的 `/health` 端点验证升级为**服务间联调验证**，覆盖 UT 无法覆盖的：
- gRPC 通信链路
- 真实 OSS 迁移
- 真实 DB 状态流转
- BFF → Identity 认证流程
- JWT 签发与验证

长期目标是替代 `tests/integration/` 目录的本地集成测试，让 CI 成为唯一的联调入口。

## 联调深度

| 深度 | 范围 | 验证内容 | 状态 |
|------|------|---------|------|
| 深度1 | BFF 启动 + JWKS | BFF 能启动并从 Identity 获取 JWKS | ✅ 已实施 |
| 深度2 | BFF 认证流程 | SMS 登录 → JWT 签发 → 调用受保护接口 | ✅ 已实施 |
| 深度3 | 端到端业务 | 上传 → 分配 → 审核 → 图片迁移 | 🔄 演进中 |

## 架构

```
┌─────────────────────────────────────────────────────────────┐
│                      CI 环境 (ruoyu-net)                      │
│                                                              │
│  ┌─────────────┐    JWKS    ┌─────────────────────────────┐ │
│  │  ruoyu-     │◄──────────│  ruoyu-teacher-api (BFF)    │ │
│  │  identity   │            │  - IdentityService__Authority│ │
│  │  :5002      │            │  - AppId/AppSecret (Jenkins) │ │
│  │             │            └──────────┬──────────────────┘ │
│  │  SMS_BYPASS │                       │ gRPC/HTTP            │
│  │  =666666    │                       ▼                     │
│  │             │            ┌─────────────────────────────┐ │
│  │  TEACHER_   │            │  ruoyu-student / mistake /   │ │
│  │  PORTAL_APP │            │  homework / ...              │ │
│  │  _ID/SECRET │            └─────────────────────────────┘ │
│  └─────────────┘                                              │
│         ▲                                                     │
│         │ CI smoke test 调用                                   │
│         │                                                     │
│  ┌──────┴──────────────────────────────────────────────┐    │
│  │ ci-smoke-test.sh (Jenkins Smoke Test stage)           │    │
│  │ 1. JWKS 获取验证                                      │    │
│  │ 2. SMS 登录 → JWT 获取                                │    │
│  │ 3. 受保护接口调用                                     │    │
│  └──────────────────────────────────────────────────────┘    │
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

- BFF → Identity `/api/auth/sms-code` 链路不通
- BFF → Identity `/api/auth/token` 链路不通
- JWT 签名验证失败（JWKS 公钥不匹配）
- BFF 角色校验失败（teacher 角色缺失）

## 深度3：端到端业务流程

### 移植 tests/integration E2E 脚本

将 `tests/integration/e2e/` 下的 4 个 Python 脚本适配到 CI 环境：

| 脚本 | 场景 | 适配要点 |
|------|------|---------|
| `01-manual-assignment.py` | 管理员分配 + 教师审核 | 改为通过 BFF 调用（非直接 MockIdentity） |
| `02-mistake-rejection.py` | 教师退回错题 | 同上 |
| `03-multi-image-mistake.py` | 多图上传 | 同上 |
| `04-multi-subject-teacher.py` | 多学科教师 | 同上 |

### 数据清理策略

CI 环境用真实 PostgreSQL，数据清理方式：
- 测试数据用固定手机号（13800001111、13800002222）+ 固定 GUID
- 测试后通过 BFF admin API 清理（非直接操作 DB）
- 或接受测试数据残留（CI 环境可重建）

## 实施清单

### 代码修改

- [x] Identity `start.sh` 添加 `TEACHER_PORTAL_APP_ID/SECRET` 环境变量
- [x] teacher_portal `Jenkinsfile-api` 注入 Jenkins Credentials + 扩展 Smoke Test
- [x] assistant_portal `Jenkinsfile-api` 同上
- [x] 创建 `tests/integration/scripts/ci-smoke-test.sh` 联调脚本

### CI 服务器操作

- [ ] 在 Jenkins 添加 `identity-test-app-id` 和 `identity-test-app-secret` 凭据
- [ ] 重启 ruoyu-identity 容器（让 DatabaseInitializer 种子应用注册）
- [ ] 触发 teacher-portal-api / assistant-portal-api 重建

### 文档更新

- [x] Identity Deployment.md 补充 CI 测试凭据配置
- [x] teacher_portal Deployment.md 补充 CI/CD 配置
- [x] assistant_portal Deployment.md 补充 CI/CD 配置
- [x] 创建本方案文档

## 与 tests/integration 的关系

| 维度 | tests/integration | CI smoke test |
|------|-------------------|---------------|
| 启动方式 | `dotnet run`（本地进程） | Docker 容器（ruoyu-net） |
| 数据库 | SQLite（零数据风险） | PostgreSQL（业务 DB） |
| Identity | MockIdentity（固定 RSA） | 真实 Identity（BypassCode=666666） |
| 凭据 | `IdentityService__Authority` 绕过 | Jenkins Credentials 注入 |
| 触发 | 手动 `./run-e2e.sh` | Jenkins pollSCM 自动触发 |

**演进方向**：深度3 完成后，`tests/integration/` 目录可废弃，CI 成为唯一联调入口。保留 `e2e/` Python 脚本作为 CI 资产。
