# Teacher Portal 部署文档

## 概述

Teacher Portal 由两部分组成：
- **后端**: ASP.NET Core Web API (.NET 8)
- **前端**: Vue 3 + Vite

本文档介绍如何在开发和生产环境中部署 Teacher Portal。

---

## 目录

1. [系统要求](#系统要求)
2. [开发环境部署](#开发环境部署)
3. [生产环境部署](#生产环境部署)
4. [配置说明](#配置说明)
5. [Docker 部署](#docker-部署)
6. [Nginx 反向代理配置](#nginx-反向代理配置)

---

## 系统要求

### 后端
- .NET 8.0 SDK 或更高版本
- SQLite（开发）或 PostgreSQL（生产）

### 前端
- Node.js 18 或更高版本
- npm 9 或更高版本

---

## 开发环境部署

### 后端部署

1. **进入后端目录**

```bash
cd backend
```

2. **还原依赖**

```bash
dotnet restore
```

3. **应用数据库迁移**

```bash
dotnet ef database update
```

4. **运行后端服务**

```bash
dotnet run
```

后端服务将在 `http://localhost:5004` 启动。

### 前端部署

1. **进入前端目录**

```bash
cd frontend
```

2. **安装依赖**

```bash
npm install
```

3. **启动开发服务器**

```bash
npm run dev
```

前端开发服务器将在 `http://localhost:5173` 启动。

---

## 生产环境部署

### 后端部署

1. **发布后端应用**

```bash
cd backend
dotnet publish -c Release -o ./publish
```

2. **配置环境变量**

创建 `appsettings.Production.json`：

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=ruoyu_teacher;Username=postgres;Password=yourpassword"
  },
  "IdentityService": {
    "GrpcUrl": "http://identity-service:5001",
    "Authority": "http://identity-service:5002",
    "AppId": "your-app-id",
    "AppSecret": "your-app-secret"
  },
  "StudentService": {
    "GrpcUrl": "http://student-service:5005"
  },
  "MistakeService": {
    "GrpcUrl": "http://mistake-service:5006"
  },
  "Admin": {
    "ApiKey": "your-admin-api-key"
  },
  "Oss": {
    "Endpoint": "your-oss-endpoint",
    "AccessKey": "your-access-key",
    "SecretKey": "your-secret-key",
    "BucketName": "ruoyu-study"
  },
  "Cors": {
    "AllowedOrigins": [
      "https://your-domain.com"
    ]
  },
  "Sso": {
    "AllowedOrigins": [
      "https://your-domain.com"
    ]
  },
  "Deployment": {
    "BasePath": "/teacher"
  }
}
```

3. **运行后端服务**

```bash
cd publish
dotnet TeacherWebApi.dll --urls "http://0.0.0.0:5004"
```

### 前端部署

1. **构建前端应用**

```bash
cd frontend
npm run build
```

构建产物将输出到 `dist` 目录。

2. **部署到 Web 服务器**

将 `dist` 目录的内容部署到 Web 服务器（如 Nginx、Apache 等）。

---

## 配置说明

### 后端配置 (appsettings.json)

| 配置项 | 说明 | 必填 |
|--------|------|------|
| ConnectionStrings.Default | 数据库连接字符串 | 是 |
| IdentityService.GrpcUrl | Identity Service gRPC 地址 | 是 |
| IdentityService.Authority | Identity Service HTTP 地址 | 是 |
| IdentityService.AppId | Identity Service 应用 ID | 是 |
| IdentityService.AppSecret | Identity Service 应用密钥 | 是 |
| StudentService.GrpcUrl | Student Service gRPC 地址 | 是 |
| MistakeService.GrpcUrl | Mistake Service gRPC 地址 | 是 |
| Admin.ApiKey | 管理员 API 密钥 | 是 |
| Oss.Endpoint | OSS 端点 | 是 |
| Oss.AccessKey | OSS 访问密钥 | 是 |
| Oss.SecretKey | OSS 密钥 | 是 |
| Oss.BucketName | OSS 桶名称 | 是 |
| Cors.AllowedOrigins | CORS 允许的源 | 是 |
| Sso.AllowedOrigins | SSO 允许的源 | 是 |
| Deployment.BasePath | 应用部署的基础路径 | 否，默认 "/" |

### 前端配置

前端通过 Vite 代理访问后端 API，配置在 `vite.config.ts`：

```typescript
export default defineConfig({
  server: {
    proxy: {
      '/api': {
        target: 'http://localhost:5004',
        changeOrigin: true,
      },
    },
  },
})
```

---

## Docker 部署

### 后端 Dockerfile

在 `backend` 目录创建 `Dockerfile`：

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5004

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["TeacherWebApi.csproj", "./"]
RUN dotnet restore "TeacherWebApi.csproj"
COPY . .
WORKDIR "/src/"
RUN dotnet build "TeacherWebApi.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "TeacherWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "TeacherWebApi.dll", "--urls", "http://0.0.0.0:5004"]
```

### 前端 Dockerfile

在 `frontend` 目录创建 `Dockerfile`：

```dockerfile
FROM node:20-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm install
COPY . .
RUN npm run build

FROM nginx:alpine
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
```

### Docker Compose

在项目根目录创建 `docker-compose.yml`：

```yaml
version: '3.8'

services:
  postgres:
    image: postgres:15-alpine
    environment:
      POSTGRES_DB: ruoyu_teacher
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: postgres
    volumes:
      - postgres_data:/var/lib/postgresql/data
    ports:
      - "5432:5432"

  backend:
    build:
      context: ./backend
      dockerfile: Dockerfile
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ConnectionStrings__Default=Host=postgres;Port=5432;Database=ruoyu_teacher;Username=postgres;Password=postgres
      - IdentityService__GrpcUrl=http://identity-service:5001
      - IdentityService__Authority=http://identity-service:5002
      - IdentityService__AppId=your-app-id
      - IdentityService__AppSecret=your-app-secret
      - StudentService__GrpcUrl=http://student-service:5005
      - MistakeService__GrpcUrl=http://mistake-service:5006
      - Admin__ApiKey=your-admin-api-key
      - Oss__Endpoint=your-oss-endpoint
      - Oss__AccessKey=your-access-key
      - Oss__SecretKey=your-secret-key
      - Oss__BucketName=ruoyu-study
      - Cors__AllowedOrigins__0=https://your-domain.com
      - Sso__AllowedOrigins__0=https://your-domain.com
    ports:
      - "5004:5004"
    depends_on:
      - postgres

  frontend:
    build:
      context: ./frontend
      dockerfile: Dockerfile
    ports:
      - "80:80"
    depends_on:
      - backend

volumes:
  postgres_data:
```

### 启动服务

```bash
docker-compose up -d
```

---

## Nginx 反向代理配置

### 前端 + 后端整合配置

```nginx
server {
    listen 80;
    server_name your-domain.com;

    # 前端静态文件
    location / {
        root /path/to/frontend/dist;
        try_files $uri $uri/ /index.html;
        
        # 缓存配置
        location ~* \.(js|css|png|jpg|jpeg|gif|ico|svg|woff|woff2|ttf|eot)$ {
            expires 1y;
            add_header Cache-Control "public, immutable";
        }
    }

    # 后端 API 代理
    location /api/ {
        proxy_pass http://localhost:5004/api/;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        
        # WebSocket 支持
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        
        # 超时配置
        proxy_connect_timeout 60s;
        proxy_send_timeout 60s;
        proxy_read_timeout 60s;
    }

    # Swagger（仅开发环境）
    location /swagger/ {
        proxy_pass http://localhost:5004/swagger/;
        proxy_set_header Host $host;
    }
}
```

### HTTPS 配置

```nginx
server {
    listen 443 ssl http2;
    server_name your-domain.com;

    ssl_certificate /path/to/cert.pem;
    ssl_certificate_key /path/to/key.pem;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_ciphers HIGH:!aNULL:!MD5;

    # 前端和后端配置同上...
}

server {
    listen 80;
    server_name your-domain.com;
    return 301 https://$server_name$request_uri;
}
```

---

## 健康检查

后端提供健康检查端点：

- `GET /health`: 返回 "healthy"

可以在监控系统或负载均衡器中使用此端点。

---

## 日志

后端使用 ASP.NET Core 内置日志系统，日志级别可在 `appsettings.json` 中配置：

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"
    }
  }
}
```

生产环境建议使用集中式日志系统（如 ELK、Seq 等）。

---

## 备份

### 数据库备份

**PostgreSQL**:

```bash
pg_dump -U postgres -d ruoyu_teacher > backup.sql
```

**SQLite**:

```bash
cp data/sqlite/ruoyu_teacher.db backup.db
```

---

## 故障排查

### 后端无法启动

1. 检查数据库连接字符串是否正确
2. 检查依赖服务（Identity Service、Student Service、Mistake Service）是否正常运行
3. 检查端口 5004 是否被占用

### 前端无法访问后端 API

1. 检查 CORS 配置
2. 检查 Nginx 代理配置
3. 检查后端服务是否正常运行

### 数据库迁移失败

1. 检查数据库连接
2. 检查迁移文件是否完整
3. 尝试删除数据库后重新应用迁移
