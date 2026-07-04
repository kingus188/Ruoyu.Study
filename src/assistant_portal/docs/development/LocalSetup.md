# LocalSetup — 本地开发环境

## 前置依赖

- .NET 8 SDK
- Node.js 20+
- PostgreSQL 15（或使用 Docker）
- Identity 服务运行中（:5002）

## 启动数据库

```bash
./script/env-script/01-postgres/start.sh
# 或本地已安装的 PostgreSQL
```

创建数据库：

```sql
CREATE DATABASE ruoyu_assistant;
```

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
