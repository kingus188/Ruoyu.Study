# LocalSetup — 本地开发环境

## 前置依赖

- .NET 8 SDK
- Node.js 20+
- PostgreSQL 12+（默认开发数据库，或使用 Docker）
- SQLite（内置 EF Core，无需 PostgreSQL 时作兜底）
- Identity 服务运行中（:5002）

## 启动数据库

```bash
./script/env-script/01-postgres/start.sh
# 或本地已安装的 PostgreSQL
```

创建数据库：

```sql
CREATE DATABASE ruoyu_study_assistant;
```

## 数据库连接策略

Assistant Portal 通过 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 组装连接串，与 mistake / student / teacher_portal 等服务保持一致：

1. 启动时先从 `appsettings.json` 读取 Consul 连接参数，调用 `AddRuoyuConsulConfiguration` 加载共享配置
2. 从 Consul KV `config/ruoyu/shared.json` 获取 `PostgreSql:Host/Port/Username/Password`
3. 当 `PostgreSql:Host`、`PostgreSql:Username`、`Database:Name` 均非空时，与本地 `Database:Name` 合成 PostgreSQL 连接串
4. 否则回退到本地 `ConnectionStrings:Default`

### 关键配置项（`backend/AssistantWebApi/appsettings.json`）

| 配置路径 | 说明 | 默认值 |
|----------|------|--------|
| ConnectionStrings:Default | 本地开发数据库连接串（仅 dev 兜底，生产由 Consul 覆盖） | `Host=localhost;Port=5432;Database=ruoyu_study_assistant;Username=phil` |
| Database:Name | 数据库名（与 Consul 的 `PostgreSql:*` 合成连接串时使用） | `ruoyu_study_assistant` |

数据库类型判定：连接串包含 `Host=` 或 `Server=`（不区分大小写）→ PostgreSQL（Npgsql），否则 SQLite（默认路径 `data/sqlite/ruoyu_assistant.db`）。

- 本地开发：`ConnectionStrings:Default` 指向本地 PostgreSQL（`Host=localhost;Username=phil`，无密码），无需 Consul 即可运行
- 生产环境：由 Consul 的 `PostgreSql:*` 覆盖，`ConnectionStrings:Default` 仅作兜底
- SQLite 模式：将 `ConnectionStrings:Default` 改为 `Data Source=data/sqlite/ruoyu_assistant.db` 即可

## 启动 Identity

```bash
./src/services/QuantumZhou.Identity/start.sh
```

## 配置 AppId/AppSecret

1. 通过 Identity 管理端或 API 注册应用：
   ```
   AppId: assistant-portal-local
   AppSecret: <生成的密钥>
   CallbackUrl: http://localhost:5021/api/auth/callback
   ```

2. 修改 `backend/AssistantWebApi/appsettings.json`：
   ```json
   "IdentityService": {
     "Authority": "http://localhost:5002",
     "AppId": "assistant-portal-local",
     "AppSecret": "<你的密钥>"
   }
   ```

## 启动后端

```bash
cd src/assistant_portal/backend
dotnet run --project AssistantWebApi/AssistantWebApi.csproj
```

默认监听 `http://localhost:5021`。

## 启动前端

```bash
cd src/assistant_portal/frontend
npm install
npm run dev
```

默认监听 `http://localhost:5176`。

## 验证

```bash
curl http://localhost:5021/health
# 期望: "healthy"
```
