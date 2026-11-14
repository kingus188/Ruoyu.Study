# 本地环境搭建 (LocalSetup)

## 前置依赖

| 依赖 | 版本 | 用途 |
|------|------|------|
| .NET SDK | 10.0+ | 后端编译与运行 |
| Node.js | 20.19+ | 前端编译与运行 |
| npm | 随 Node.js | 前端包管理 |

## 后端配置

### 1. 还原依赖

```bash
cd src/user_portal
dotnet restore
```

### 2. 配置文件

开发环境默认配置在 `backend/appsettings.json`，无需修改即可本地运行（所有下游服务指向 localhost）。

关键配置项：

| 配置节 | 默认值 | 说明 |
|--------|--------|------|
| IdentityService:Authority | http://localhost:5002 | Identity Service HTTP 认证地址 |
| StudentService:Url | http://localhost:5005 | Student Service HTTP 地址 |
| MistakeService:Url | http://localhost:5007 | Mistake Service HTTP 地址 |
| MistakeService:ApiKey | （空） | Caller credential for Emenda Standalone, sent as `X-Emenda-Api-Key` |
| TeacherPortal:Url | http://localhost:5004 | Teacher Portal 内部地址（后端服务间调用） |
| TeacherPortal:AdminApiKey | (空) | 为空时 check-teacher 返回 false |
| Cors:AllowedOrigins | localhost:5173, 5174 | 允许的前端源 |

### 3. 下游服务

本地开发需要以下服务运行：

| 服务 | 端口 | 必须 | 说明 |
|------|------|------|------|
| Identity Service | 5002 (HTTP) | 是 | 用户认证 |
| Student Service | 5005 (HTTP) | 是 | 学生/图片/上传记录 |
| Mistake Service | 5007 (HTTP) | 是 | 错题管理 |
| Teacher Portal | 5004 (HTTP) | 否 | 教师检查（AdminApiKey 为空时自动降级） |

> OSS 访问通过 Student/Mistake HTTP 服务代理（StageImage、GetPresignedUrl），User Portal 不直接连接 OSS，无需配置 OSS 凭证或端点。

## 前端配置

```bash
cd src/user_portal/frontend
npm install
```

前端开发服务器通过 Vite 代理将 `/api` 转发到 `http://localhost:5003`，将 `/teacher` 转发到 `http://localhost:5004`（见 `frontend/vite.config.ts`）。
