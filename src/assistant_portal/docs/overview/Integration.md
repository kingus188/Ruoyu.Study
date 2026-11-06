# Integration — 集成矩阵

## 集成总表

| 目标 | 协议 | 方向 | 用途 | 降级策略 |
|------|------|------|------|---------|
| **Assistant UI** | HTTP | 入 | 助教前端调用 | 无降级 |
| **PostgreSQL** | TCP | 出 | `assistant_accounts` / `assistant_subjects` 表读写 | 无可降级，返回 500 |
| **SignaCore** | HTTP | 出 | JWT 签发（`POST /api/auth/token`）+ JWKS 公钥验证（OIDC discovery）+ 回调接收 + 网关用户搜索/授予/撤销角色；管理端托管登录（独立应用）与账户搜索/批量读取（[管理端](../modules/AdminConsole.md)，ADR-0030） | 登录/刷新失败返回 401/502；管理端账户服务不可用时返回 502 |
| **Teacher Portal** | HTTP | 出 | 助教-教师身份互斥校验（规划中，**未实现**；见 [assistant_accounts](../database/tables/assistant_accounts.md)） | — |
| **Mistake 服务** | gRPC | 出 | 错题上传、审核、查询 | 调用方重试或前端报错 |
| **Doctheca** | HTTP | 出 | 文档上传、解析结果查询 | 调用方重试或前端报错 |
| **Quaestura** | HTTP | 出 | 题目管理、标签管理 | 调用方重试或前端报错 |

## HTTP API（入方向）

> 当前实现：Auth 模块 + Admin 模块 + Mistake 模块（错题上传/审核/查看，复用自共享库）+ 健康检查。Document/Quaestura 模块待实现。

### 认证端点（AuthController）

| 方法 | 路径 | 鉴权 | 说明 |
|------|------|------|------|
| POST | `/api/auth/send-sms-code` | AllowAnonymous | 发送短信验证码（调 Identity `/api/auth/sms-code`） |
| POST | `/api/auth/sms-login` | AllowAnonymous | 短信验证码登录（调 Identity `/api/auth/token` grant_type=sms） |
| POST | `/api/auth/callback` | AllowAnonymous | Identity 回调端点，返回 `roles: ["assistant"]` |
| POST | `/api/auth/sso` | AllowAnonymous | SSO 跳转入口（grant_type=refresh_token，返回 HTML 写 localStorage） |
| GET | `/api/auth/me` | JWT | 当前用户信息（含 subjects + students） |
| GET | `/api/auth/check-assistant` | X-Admin-Key | 远程查询是否助教（query: userId/phone） |

### 管理端点（AdminController，全部 X-Admin-Key 鉴权）

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | `/api/admin/assistants` | 列出所有助教（含 subjects） |
| POST | `/api/admin/assistants` | 按手机号添加助教（含初始 subjects） |
| POST | `/api/admin/assistants/by-user` | 按 UserId 添加助教（支持绑定已有手机号记录） |
| DELETE | `/api/admin/assistants/by-user/{userId}` | 按 UserId 删除助教 |
| DELETE | `/api/admin/assistants/{phone}` | 按手机号删除助教 |
| GET | `/api/admin/identity-users` | 调 Identity 网关搜索用户，附带 `isAssistant` 标记 |
| POST | `/api/admin/identity-users/{userId}/grant-assistant` | 给 Identity 用户授予 assistant 角色 |
| POST | `/api/admin/identity-users/{userId}/revoke-assistant` | 撤销 assistant 角色 |
| GET | `/api/admin/assistants/{userId}/subjects` | 获取助教学科列表 |
| PUT | `/api/admin/assistants/{userId}/subjects` | 全量替换助教学科 |
| POST | `/api/admin/assistants/{userId}/subjects/{subject}` | 增加单个学科 |
| DELETE | `/api/admin/assistants/{userId}/subjects/{subject}` | 删除单个学科 |
| GET | `/api/admin/available-subjects` | 返回 1-9 学科静态枚举 |

### 业务端点

| 方法 | 路径前缀 | 说明 | 状态 |
|------|---------|------|------|
| `/api/mistake/*` | 错题上传/审核/查询（复用共享库 Controller） | 已实现 |
| `/api/image/*` | 图片上传/代理（复用共享库 ImageUploadController） | 已实现 |
| `/api/pending/*` `/api/upload-record/*` | 上传记录管理（复用共享库 UploadRecordController） | 已实现 |
| `/api/enum-options` | 科目/年级/状态枚举（与教师端一致） | 已实现 |
| `/api/document/*` | 文档上传/查询 | 规划中 |
| `/api/question-bank/*` | 题库管理 | 规划中 |
| `/health` | 健康检查 | 已实现 |

## 失败语义

### Identity 调用失败

- **Token 签发失败**：登录接口返回 401（用户名密码错误）或 502（Identity 不可达）
- **Callback 超时（2s）**：Identity 静默吞掉异常，Token 仍签发但 roles 为空；Assistant Portal 二次校验时拒绝
- **JWKS 不可达**：JWT 验证失败，所有需鉴权接口返回 401

### 下游服务失败

- Mistake / Doctheca / Quaestura 调用失败时，Assistant Portal 返回 502 + 错误码，前端展示错误提示
- 不做自动重试，由用户手动重试

## 调用方权限

| 调用方 | 鉴权方式 | 权限范围 |
|--------|---------|---------|
| 助教前端 | JWT Bearer | 所有 `/api/*` 端点 |
| Identity 回调 | AppId/AppSecret 头 | `POST /api/auth/callback` |
| 管理员（Admin Portal） | `X-Admin-Key` | `/api/admin/*` + `/api/auth/check-assistant` |
| 其他 Portal 远程查询 | `X-Admin-Key` | `GET /api/auth/check-assistant` |
