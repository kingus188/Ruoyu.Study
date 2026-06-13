---
description: Dockerfile 最佳实践与检查规范，适用于所有包含 Dockerfile 的项目
globs:
  - "**/Dockerfile"
  - "**/Dockerfile.*"
  - "scripts/**/build.sh"
---

# Dockerfile 最佳实践

## 检查工具

运行完整检查：

```bash
./scripts/docker-check.sh
```

## 基本规范

1. **多阶段构建**：构建阶段与生产阶段分离，减小最终镜像体积
2. **依赖锁定**：前端使用 `npm ci` + `package-lock.json`，禁止仅用 `npm install`
3. **.dockerignore**：根目录必须有 `.dockerignore`，排除 `.git`、`node_modules`、`**/bin`、`**/obj`、`dist`、`.vs`
4. **镜像源配置**：前端 Dockerfile 配置华为云 npm 镜像源
5. **健康检查**：生产镜像应包含 `HEALTHCHECK` 指令
6. **安全**：使用非 root 用户、轻量级基础镜像（alpine）、避免暴露不必要端口

## 常见问题

- COPY 路径必须与实际项目结构匹配（注意 scripts/ 下的编号）
- 必须提交 `package-lock.json` 到仓库
- 镜像体积过大时考虑多阶段构建 + .dockerignore + 清理构建缓存
