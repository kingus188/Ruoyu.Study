# System Context — 系统上下文

## 服务定位

`assistant_portal` 是 Ruoyu.Study 平台的**助教门户服务**，作为对外助教的统一入口。承担：

- 助教身份认证（通过 Identity 服务签发 JWT）
- 业务能力 BFF（代理调用 Mistake / DocLibrary / QuestionBank 等下游服务）

## 上下游关系

```
┌──────────────┐
│  Assistant   │
│  UI (HTTP)   │
└──────┬───────┘
       │ HTTP (5021)
       ▼
┌──────────────────────────────────────┐
│  Assistant Portal API (BFF)          │
│  - Auth: SmsLogin / CheckAssistant   │
│  - Mistake BFF                       │
│  - DocLibrary BFF                    │
│  - QuestionBank BFF                  │
└──┬───────────────────────────────┬───┘
   │                               │
   │ HTTP (token)                  │ HTTP (callback)
   ▼                               ▼
┌──────────────────┐         ┌──────────────────┐
│  QuantumZhou     │         │  Assistant       │
│  Identity        │         │  Portal DB       │
│  (HTTP :5002)    │         │  (PostgreSQL)    │
│  /.well-known/   │         │  assistant_      │
│  jwks            │         │  accounts        │
└──────────────────┘         └──────────────────┘

BFF 下游调用：
  → Mistake Service (gRPC :5006)         错题上传/审核
  → DocLibrary (HTTP :5012)              文档上传
  → QuestionBank (HTTP :5007)            题库管理
  → Student Service (gRPC :5005)         学生信息查询（如需）
```

## 上游调用方

| 调用方 | 协议 | 用途 |
|--------|------|------|
| 助教前端 | HTTP (5021) | 助教所有业务操作 |
| Identity 回调 | HTTP (5021) | Identity 签发 Token 时回调获取 roles |

## 下游依赖

| 依赖 | 类型 | 用途 |
|------|------|------|
| PostgreSQL | 数据库 | `assistant_accounts` 表（助教身份事实源） |
| QuantumZhou.Identity | 认证服务 | JWT 签发 + JWKS 公钥验证 |
| Mistake 服务 | gRPC | 错题上传、审核、查询 |
| DocLibrary | HTTP | 文档上传、解析 |
| QuestionBank | HTTP | 题库管理 |

## 端口分配

| 用途 | 端口 | 协议 | 对外/内部 |
|------|------|------|-----------|
| Assistant Portal API | 5021 | HTTP | 对外 |
| Assistant Portal Frontend (dev) | 5176 | HTTP | 内部 |
| PostgreSQL | 5432 | TCP | 内部 |

## 服务边界

- **负责**：助教身份管理、助教业务 BFF 代理
- **不负责**：业务数据存储（除 `assistant_accounts`）、用户管理、教师管理
- **不调用其他 Portal**：与 Teacher Portal / User Portal 平级，不互相调用
