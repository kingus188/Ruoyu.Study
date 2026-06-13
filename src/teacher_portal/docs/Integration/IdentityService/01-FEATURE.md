# Identity Service 集成 (IdentityService)

## 核心用户故事

> 作为 Teacher Portal，我需要与 Identity Service 交互以完成用户认证、Token 获取和用户搜索。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| AuthGrpcService.GetToken | 出 | gRPC | SMS 登录获取 Token、SSO Token 交换 |
| POST /api/auth/callback | 入 | HTTP | Identity 回调验证教师角色 |
| GET /api/gateway/users/search | 出 | HTTP | 搜索 Identity 用户 |
| POST /api/gateway/users/batch | 出 | HTTP | 批量获取用户信息 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| gRPC 调用失败（登录） | 返回 502 Bad Gateway |
| HTTP 调用失败（搜索用户） | 降级：返回空列表 |
| HTTP 调用失败（批量查询） | 降级：使用已有信息 |

## 配置

| 配置项 | 说明 |
|--------|------|
| IdentityService:GrpcUrl | gRPC 地址（默认 localhost:5001） |
| IdentityService:Authority | HTTP 地址（默认 localhost:5002） |
| IdentityService:AppId | 应用 ID |
| IdentityService:AppSecret | 应用密钥 |

## 认证方式

- gRPC 调用：通过 AppId/AppSecret 在请求 Metadata 中传递
- HTTP 调用：通过 X-Admin-AppId 和 X-Admin-AppSecret 请求头
- 回调接口：AllowAnonymous，无认证要求

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
