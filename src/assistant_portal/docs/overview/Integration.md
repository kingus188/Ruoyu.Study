# Integration — 集成矩阵

## 集成总表

| 目标 | 协议 | 方向 | 用途 | 降级策略 |
|------|------|------|------|---------|
| **Assistant UI** | HTTP | 入 | 助教前端调用 | 无降级 |
| **PostgreSQL** | TCP | 出 | `assistant_accounts` 表读写 | 无可降级，返回 500 |
| **QuantumZhou.Identity** | HTTP | 出 | JWT 签发（`POST /api/auth/token`）+ JWKS 公钥验证（OIDC discovery）+ 回调接收 | 登录/刷新失败返回 401/502 |
| **Mistake 服务** | gRPC | 出 | 错题上传、审核、查询 | 调用方重试或前端报错 |
| **DocLibrary** | HTTP | 出 | 文档上传、解析结果查询 | 调用方重试或前端报错 |
| **QuestionBank** | HTTP | 出 | 题目管理、标签管理 | 调用方重试或前端报错 |

## HTTP API（入方向，待实现）

> 本节为后续实现规划，当前仅有 `/health` 健康检查。

### 认证端点（规划中）

| 方法 | 路径 | 说明 |
|------|------|------|
| POST | `/api/auth/sms-login` | 短信验证码登录（grant_type=sms） |
| POST | `/api/auth/refresh` | 刷新 Token |
| GET | `/api/auth/me` | 当前用户信息 |
| POST | `/api/auth/callback` | Identity 回调端点（返回 roles） |
| GET | `/api/auth/check-assistant` | 远程查询是否助教（带 X-Admin-Key） |

### 业务端点（规划中）

| 方法 | 路径前缀 | 说明 |
|------|---------|------|
| `/api/mistake/*` | 错题上传/审核/查询 | 代理 Mistake 服务 |
| `/api/document/*` | 文档上传/查询 | 代理 DocLibrary |
| `/api/question-bank/*` | 题库管理 | 代理 QuestionBank |
| `/health` | 健康检查 | 已实现 |

## 失败语义

### Identity 调用失败

- **Token 签发失败**：登录接口返回 401（用户名密码错误）或 502（Identity 不可达）
- **Callback 超时（2s）**：Identity 静默吞掉异常，Token 仍签发但 roles 为空；Assistant Portal 二次校验时拒绝
- **JWKS 不可达**：JWT 验证失败，所有需鉴权接口返回 401

### 下游服务失败

- Mistake / DocLibrary / QuestionBank 调用失败时，Assistant Portal 返回 502 + 错误码，前端展示错误提示
- 不做自动重试，由用户手动重试

## 调用方权限

| 调用方 | 鉴权方式 | 权限范围 |
|--------|---------|---------|
| 助教前端 | JWT Bearer | 所有 `/api/*` 端点 |
| Identity 回调 | AppId/AppSecret 头 | `POST /api/auth/callback` |
| 其他 Portal 远程查询 | `X-Admin-Key` | `GET /api/auth/check-assistant` |
