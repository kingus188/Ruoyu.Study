# 本地环境搭建 (LocalSetup)

## 前置依赖

| 依赖 | 版本 | 用途 |
|------|------|------|
| .NET SDK | 8.0 | 编译运行后端 |
| Node.js | 18+ | 前端开发（如需） |
| SQLite | 内置于 EF Core | 开发数据库 |

## 克隆与还原

```bash
cd src/teacher_portal
dotnet restore backend/TeacherWebApi.csproj
```

## 配置

配置文件：`backend/appsettings.json`

### 必须配置项

| 配置路径 | 说明 | 默认值 |
|----------|------|--------|
| ConnectionStrings:Default | 数据库连接字符串 | `Data Source=data/sqlite/ruoyu_teacher.db` |
| IdentityService:Authority | Identity Service HTTP 地址 | `http://localhost:5002` |
| IdentityService:AppId | Teacher Portal 在 Identity 注册的 AppId | 空 |
| IdentityService:AppSecret | Teacher Portal 在 Identity 注册的 AppSecret | 空 |
| StudentService:Url | Student Service HTTP 地址 | `http://localhost:5005` |
| MistakeService:BaseUrl | Mistake Service HTTP 地址 | `http://localhost:5007` |

### 可选配置项

| 配置路径 | 说明 | 默认值 |
|----------|------|--------|
| Admin:ApiKey | 管理员接口认证 Key | `test-admin-key-2026` |
| Sso:AllowedOrigins | SSO 允许的来源域名 | `["http://localhost:5173", "https://ry.zhoufan.asia"]` |
| Cors:AllowedOrigins | CORS 允许的来源域名 | `["http://localhost:5174"]` |
| Oss:Endpoint | OSS 端点 | `localhost:8333` |
| Oss:BucketName | OSS 桶名 | `ruoyu-study` |

### 子路径部署说明

- 当前 `/teacher` 子路径访问由前端 Nginx 代理实现，不依赖后端 `Deployment:BasePath` 配置。
- Nginx 会将 `/teacher/api/` 反代到后端裸 `/api/`，因此后端仍按根路径暴露接口。
- 如果未来要让后端自己感知 `/teacher` 前缀，需要单独补 `UsePathBase` 等配套逻辑，而不是只加环境变量。

## 数据库初始化

应用启动时自动执行迁移（Program.cs 中调用 DatabaseInitializer.InitializeAsync），无需手动操作。

如需手动迁移：
```bash
cd backend
dotnet ef database update
```

## 下游服务依赖

Teacher Portal 依赖以下服务运行：
- Identity Service (端口 5002，HTTP/OIDC)
- Student Service (端口 5005，HTTP)
- Mistake Service (端口 5007，HTTP)

如需完整启动所有服务，参考项目根目录的 `start-all.sh` 脚本。
