# User Portal 部署说明

## 目录

1. [系统架构](#系统架构)
2. [环境要求](#环境要求)
3. [后端部署](#后端部署)
4. [前端部署](#前端部署)
5. [配置说明](#配置说明)

---

## 系统架构

User Portal 由两部分组成：

- **后端** (WebApi): ASP.NET Core Web API，提供 REST API 服务
- **前端**: Vue 3 + Vite 单页应用

**依赖的微服务**:

- Identity Service: 用户认证服务
- Student Service: 学生管理服务
- Mistake Service: 错题管理服务
- OSS: 对象存储服务

---

## 环境要求

### 后端环境要求

- .NET 8.0 SDK 或更高版本
- 操作系统: Windows / Linux / macOS

### 前端环境要求

- Node.js 18+
- npm 或 yarn

---

## 后端部署

### 1. 配置文件

修改 `appsettings.json` 配置文件：

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "IdentityService": {
    "GrpcUrl": "http://identity-service:5001",
    "Authority": "http://identity-service:5002"
  },
  "StudentService": {
    "GrpcUrl": "http://student-service:5005"
  },
  "MistakeService": {
    "GrpcUrl": "http://mistake-service:5006"
  },
  "Oss": {
    "Endpoint": "oss-endpoint:8333",
    "AccessKey": "your-access-key",
    "SecretKey": "your-secret-key",
    "BucketName": "ruoyu-study"
  },
  "Cors": {
    "AllowedOrigins": [
      "https://your-domain.com"
    ]
  },
  "TeacherPortal": {
    "InternalUrl": "http://teacher-portal:5004",
    "AdminApiKey": "your-admin-api-key",
    "SsoPath": "/api/auth/sso"
  }
}
```

### 2. 构建和运行

#### 开发环境

```bash
cd user_portal/backend
dotnet run
```

服务将在 `http://localhost:5003` 启动

#### 生产环境

```bash
cd user_portal/backend
dotnet publish -c Release -o ./publish

# 运行
cd publish
dotnet WebApi.dll
```

或者使用 Docker:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["backend/WebApi.csproj", "backend/"]
RUN dotnet restore "backend/WebApi.csproj"
COPY . .
WORKDIR "/src/backend"
RUN dotnet build "WebApi.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "WebApi.dll"]
```

### 3. 环境变量配置

也可以通过环境变量覆盖配置：

| 环境变量 | 说明 |
|----------|------|
| IdentityService__GrpcUrl | Identity Service gRPC 地址 |
| IdentityService__Authority | Identity Service 认证地址 |
| StudentService__GrpcUrl | Student Service gRPC 地址 |
| MistakeService__GrpcUrl | Mistake Service gRPC 地址 |
| Oss__Endpoint | OSS 端点 |
| Oss__AccessKey | OSS 访问密钥 |
| Oss__SecretKey | OSS 密钥 |
| Oss__BucketName | OSS 桶名 |
| Cors__AllowedOrigins__0 | 允许的 CORS 源 |

---

## 前端部署

### 1. 环境配置

根据部署环境修改 `vite.config.ts` 中的代理配置（开发环境）：

```typescript
server: {
  proxy: {
    '/api': {
      target: 'http://your-backend-api.com',
      changeOrigin: true,
    },
    '/teacher': {
      target: 'http://your-teacher-portal.com',
      changeOrigin: true,
      rewrite: (path) => path.replace(/^\/teacher/, ''),
    },
  },
}
```

### 2. 构建

```bash
cd user_portal/frontend
npm install
npm run build
```

构建产物将输出到 `dist` 目录。

### 3. 部署

#### 使用 Nginx

```nginx
server {
    listen 80;
    server_name your-domain.com;

    root /path/to/frontend/dist;
    index index.html;

    location / {
        try_files $uri $uri/ /index.html;
    }

    location /api {
        proxy_pass http://backend-api:5003;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
    }

    location /teacher {
        proxy_pass http://teacher-portal:5004;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        rewrite ^/teacher(.*) $1 break;
    }
}
```

#### 使用 Docker

```dockerfile
FROM node:20-alpine AS build
WORKDIR /app
COPY frontend/package*.json ./
RUN npm install
COPY frontend/ .
RUN npm run build

FROM nginx:alpine
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/nginx.conf
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
```

---

## 配置说明

### 后端配置详解

#### IdentityService

| 配置项 | 说明 |
|--------|------|
| GrpcUrl | Identity Service 的 gRPC 服务地址 |
| Authority | JWT 认证的 Authority 地址 |

#### StudentService

| 配置项 | 说明 |
|--------|------|
| GrpcUrl | Student Service 的 gRPC 服务地址 |

#### MistakeService

| 配置项 | 说明 |
|--------|------|
| GrpcUrl | Mistake Service 的 gRPC 服务地址 |

#### Oss

| 配置项 | 说明 |
|--------|------|
| Endpoint | OSS 服务端点 |
| AccessKey | OSS 访问密钥 |
| SecretKey | OSS 密钥 |
| BucketName | 存储桶名称 |

#### Cors

| 配置项 | 说明 |
|--------|------|
| AllowedOrigins | 允许跨域的源地址数组 |

#### TeacherPortal

| 配置项 | 说明 |
|--------|------|
| InternalUrl | Teacher Portal 内部访问地址 |
| AdminApiKey | 访问 Teacher Portal 的 API Key |
| SsoPath | Teacher Portal SSO 路径 |

---

## Swagger 文档

开发环境下，访问 `http://localhost:5003/swagger` 可以查看 Swagger API 文档。

