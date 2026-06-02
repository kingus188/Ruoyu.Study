# Dockerfile 最佳实践指南

## 概述

本文档描述了 Ruoyu.Study 项目中 Dockerfile 的最佳实践和检查工具的使用方法。

## 检查工具使用

### 运行完整检查（推荐）

```bash
# 方式 1：使用 pre-commit 检查
./scripts/pre-commit.sh --docker-check-only

# 方式 2：直接使用 docker-check.sh
./scripts/docker-check.sh
```

### 检查内容

检查工具会验证以下内容：

1. **基本语法**
   - 必须包含 FROM 指令
   - 建议包含 WORKDIR 指令
   - 避免使用 npm install -g

2. **路径引用**
   - 检查 COPY 路径是否存在
   - 检测常见的路径错误（如编号不匹配）

3. **依赖锁定**
   - 推荐使用 npm ci 和 package-lock.json
   - 避免仅使用 npm install（可能导致版本漂移）

4. **最佳实践**
   - 检查 .dockerignore 存在
   - 提示多阶段构建优化建议

## Dockerfile 最佳实践

### 1. 多阶段构建

```dockerfile
# 构建阶段
FROM node:20-alpine AS frontend-build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

# 生产阶段
FROM nginx:1.30.0-alpine AS final
COPY --from=frontend-build /app/dist /usr/share/nginx/html
```

### 2. 依赖锁定

✅ **推荐做法**：
```dockerfile
COPY package*.json ./
RUN npm ci --registry=${NPM_REGISTRY}
```

❌ **不推荐**：
```dockerfile
COPY package.json ./
RUN npm install
```

### 3. 使用 .dockerignore

确保根目录有 .dockerignore 文件，避免复制不必要的文件：

```
.git
node_modules
**/bin
**/obj
dist
.vs
```

### 4. 镜像源配置

```dockerfile
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
```

### 5. 健康检查

```dockerfile
HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5002/health || exit 1
```

### 6. 安全最佳实践

- 使用非 root 用户
- 避免暴露不必要的端口
- 使用轻量级基础镜像（alpine）

## 常见问题和解决方案

### 问题 1：路径引用错误

**问题**：Dockerfile 中的 COPY 路径与实际项目结构不匹配

**示例**（错误）：
```dockerfile
COPY scripts/7.teacher-portal/2.build.web/nginx.conf /etc/nginx/nginx.conf
```

**示例**（正确）：
```dockerfile
COPY scripts/8.teacher-portal/2.build.web/nginx.conf /etc/nginx/nginx.conf
```

**检查工具**：`docker-check.sh` 会自动检测这类问题

### 问题 2：缺少 package-lock.json

**问题**：Dockerfile 使用 `npm install` 而非 `npm ci`，导致依赖版本不固定

**解决方案**：
1. 确保项目包含 package-lock.json
2. 修改 Dockerfile 使用 npm ci
3. 提交 package-lock.json 到仓库

### 问题 3：镜像体积过大

**优化方案**：
1. 使用多阶段构建
2. 使用 .dockerignore 排除不必要文件
3. 清理构建缓存
4. 使用更小的基础镜像

## 本地验证流程

### 1. 静态检查（无需 Docker）

```bash
./scripts/docker-check.sh
```

### 2. 构建验证（需安装 Docker）

```bash
# 单个服务构建
cd scripts/5.mistake/1.build
./build.sh

# 或使用完整检查
./scripts/pre-commit.sh
```

## CI/CD 集成建议

### GitHub Actions / Gitee Go 示例

```yaml
jobs:
  docker-check:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      
      - name: Dockerfile 检查
        run: ./scripts/docker-check.sh
        
      - name: 构建验证
        run: ./scripts/pre-commit.sh --docker-check-only
```

## 相关文档

- [pre-commit-check.md](../.testcode/docs/pre-commit-check.md) - 提交前检查指南
- [deployment.md](./deployment.md) - 部署文档

## 更新日志

- 2026-05-30: 增加 docker-check.sh 工具，修复路径引用问题
