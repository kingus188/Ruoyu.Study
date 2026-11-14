# Design — 架构设计

## 总体架构

Assistant Portal 采用 BFF（Backend For Frontend）模式，作为助教前端的统一入口，代理调用下游业务服务。

```
┌─────────────────────────────────────────────────────────┐
│                    Assistant Portal                      │
│  ┌──────────────────────────────────────────────────┐   │
│  │  Frontend (Vue 3 + TS + Vite) :5176 (dev)      │   │
│  └────────────────────┬─────────────────────────────┘   │
│                       │ HTTP                            │
│  ┌────────────────────▼─────────────────────────────┐   │
│  │  Backend (ASP.NET Core 10) :5021                  │   │
│  │  - JWT Bearer (OIDC Authority)                   │   │
│  │  - AuthEndpoints (SmsLogin/Callback/Me)          │   │
│  │  - MistakeBff / DocBff / QuaesturaBff         │   │
│  └────┬──────────┬───────────────┬──────────┬───────┘   │
│       │          │               │          │           │
│  ┌────▼────┐ ┌───▼────┐  ┌──────▼─────┐ ┌──▼────────┐ │
│  │ Identity│ │Student │  │ Doctheca │ │ Mistake   │ │
│  │ :5002   │ │gRPC:5005│  │ HTTP:5012 │ │ gRPC:5006 │ │
│  └─────────┘ └────────┘  └────────────┘ └───────────┘ │
└─────────────────────────────────────────────────────────┘
```

## 认证架构

### 方案：JWT Bearer（SignaCore 签发，HTTP 调用）

Assistant Portal 的 API 通过 JWT Bearer Token 认证，与 Teacher Portal 模式完全一致：

1. **登录**：前端 POST `/api/auth/sms-login`（phone + code），Assistant Portal 后端调用 Identity `POST /api/auth/token`（grant_type=sms，AppId/AppSecret 通过 `X-Admin-AppId` / `X-Admin-AppSecret` 头传递）
2. **Identity 回调**：Identity 签发 Token 时，根据 AppId 查到 Assistant Portal 注册的 `CallbackUrl`，POST `{"user_id": "<accountId>"}`，Assistant Portal 检查 `assistant_accounts` 表，命中则返回 `roles: ["assistant"]`
3. **JWT 装配**：Identity 把 `roles` 转成 `ClaimTypes.Role` claim，写入 JWT
4. **请求**：前端在每次 API 请求中携带 `Authorization: Bearer <JWT>`，ASP.NET Core JWT Bearer 中间件通过 OIDC discovery 验证

### 与 Teacher Portal 的关系

**完全独立**：
- 独立 AppId/AppSecret
- 独立 CallbackUrl
- 独立 `assistant_accounts` 表
- 独立 JWT 角色 `assistant`

**身份互斥**：
- 一个 Identity 账户要么是教师要么是助教
- `assistant_accounts.user_id` 不与 `teacher_accounts.user_id` 重叠
- 管理员登记助教时需校验该账户不在 `teacher_accounts` 表中（反之亦然）

## 关键设计决策

| 决策 | 原因 |
|------|------|
| 独立 BFF 而非 Teacher Portal 内嵌 | 职责清晰，权限边界明确，避免 Teacher Portal 膨胀 |
| 复用 Identity 而非自建认证 | 统一身份中心，避免账户分裂 |
| 复用下游服务而非重写 | 错题/文档/题库能力已成熟，无需重复造轮子 |
| 互斥身份而非多角色叠加 | 业务上助教和教师权限边界清晰，无需兼任；避免 Identity 多 Callback 聚合改造 |
| PostgreSQL | 助教需持久化且需事务一致性，与 Teacher Portal 一致 |

### 管理端助教列表分页

管理端 `GET /assistant/api/console/assistants` 接受 `keyword?`、`subject?`、`page=1`、`pageSize=20`。`page` 非正数取 1，`pageSize` 非正数取 20、上限 100；`AssistantDbService.GetAssistantsPage` 在数据库 `IQueryable` 上按 userId、phone、username 和 subject 过滤，计算过滤后的 `total`，再按创建顺序稳定倒序执行 `Skip/Take`。响应固定为：

```json
{
  "success": true,
  "data": { "items": [], "total": 0, "page": 1, "pageSize": 20 }
}
```

管理端前端只渲染服务端返回的当前页，不允许先加载全表再做前端切片或仅对当前页筛选。

## 端口与数据库

| 资源 | 值 |
|------|-----|
| 后端 HTTP | 5021 |
| 前端 dev | 5176 |
| 数据库 | `ruoyu_assistant` (PostgreSQL，Consul 共享配置) |
| Identity AppId | 部署时通过 Identity 注册接口登记获取 |

## 关键文件

| 文件 | 用途 |
|------|------|
| `backend/AssistantWebApi/Program.cs` | 服务启动配置 + JWT Bearer (OIDC Authority) + gRPC Client + DbContext + ISubjectResolver |
| `backend/AssistantWebApi/Subjects/AssistantSubjectResolver.cs` | 助教 ISubjectResolver 实现，查询 `assistant_subjects` 表返回当前助教授权科目 |
| `backend/AssistantWebApi/Database/AssistantDbContext.cs` | EF Core DbContext（含 AssistantAccounts / AssistantSubjects） |
| `backend/AssistantWebApi/Database/AssistantDbContextFactory.cs` | 设计时 DbContext 工厂（支持 `dotnet ef migrations add`） |
| `backend/AssistantWebApi/Database/Entity/AssistantAccount.cs` | 助教账户实体 |
| `backend/AssistantWebApi/Database/Entity/AssistantSubject.cs` | 助教科目实体 |
| `backend/AssistantWebApi/Database/AssistantDbService.cs` | 账号 + 学科 CRUD 服务（Singleton，与 TeacherDbService 模式一致） |
| `backend/AssistantWebApi/Controllers/AuthController.cs` | 认证端点：sms-login / callback / me / sso / check-assistant / send-sms-code |
| `backend/AssistantWebApi/Controllers/ConsoleAssistantsController.cs` | 管理端点（`/assistant/api/console/*`，ADR-0030）：助教授予/撤销、学科、SignaCore 账户搜索 |

## BFF 共享库引用

Assistant Portal 同时引用两个 BFF 共享库以复用教师端审核/查看和学生端上传：

| 共享库 | 内容 | 来源 Portal |
|--------|------|------------|
| `Ruoyu.Study.MistakeReviewBff.Shared` | MistakeReviewController（11 端点：审核/查看/重分析/退回）+ ISubjectResolver + DTO | teacher_portal |
| `Ruoyu.Study.MistakeUploadBff.Shared` | ImageUploadController（4 端点）+ UploadRecordController（8 端点）+ DTO + Mappings | user_portal |
| `Ruoyu.Study.MistakeBff.HttpClients` | Mistake / Student HTTP Client（集中定义避免两个 BFF 共享库重复定义类型） | teacher_portal、user_portal、assistant_portal |

详细共享库设计见 [ruoyu.common BFF 共享库文档](../../../ruoyu.common/docs/bff-shared/README.md)与 [助教侧 Mistake 模块](../modules/Mistake/README.md)。

### ISubjectResolver 实现

助教与教师一样绑定学科。`AssistantSubjectResolver.GetSubjectIds(user)` 从 JWT 提取 userId，查询 `assistant_subjects` 表返回该助教授权的科目列表：

- 助教未分配任何科目 → 返回空列表 → Mistake 接口返回空结果（前端提示"请联系管理员分配科目"）
- 助教分配多个科目 → 返回 `[2, 5, 7]` 等 → Mistake 接口按科目过滤
- 助教分配全部 9 个科目 → 返回 `[1..9]` → Mistake 接口不过滤科目

与教师端 `TeacherSubjectResolver` 实现模式完全一致，仅数据源从 `teacher_subjects` 改为 `assistant_subjects`。
