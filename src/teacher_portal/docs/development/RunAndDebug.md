# 启动与调试 (RunAndDebug)

## 启动后端

```bash
cd backend
dotnet run
```

服务默认监听 `http://localhost:5004`。

## 启动前端

```bash
cd frontend
npm install
npm run dev
```

前端默认监听 `http://localhost:5174`。

## 调试

### VS Code

1. 打开 `src/teacher_portal/` 目录
2. 按 F5 启动调试（需配置 `.vscode/launch.json`）

### 命令行

```bash
cd backend
dotnet run --environment Development
```

### 运行测试

```bash
cd test/TeacherWebApi.Tests
dotnet test
```

测试使用 `appsettings.Testing.json` 配置，自动使用 SQLite 内存数据库。

## Swagger

开发环境启动后访问 `http://localhost:5004/swagger` 查看 API 文档。

## 常见启动问题

| 问题 | 原因 | 解决 |
|------|------|------|
| 端口 5004 被占用 | 其他进程占用 | 修改 `launchSettings.json` 中的端口 |
| gRPC 连接失败 | 下游服务未启动 | 先启动 Identity/Student/Mistake 服务 |
| 数据库迁移失败 | 数据库文件权限 | 检查 `data/sqlite/` 目录权限 |
