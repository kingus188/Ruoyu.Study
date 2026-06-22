# Deployment — Docker 部署与配置

## Docker 构建

### Dockerfile 位置

`src/Dockerfile`（与 .NET 项目的 `src/Host/Dockerfile` 对应）

### 构建阶段

Dockerfile 包含三个阶段：

1. **frontend-build**：Node 20 构建 Vue 3 前端 → 输出到 wwwroot/
2. **builder**：Python 3.13 安装依赖
3. **final**：运行时镜像，包含前端产物 + Python 应用

### 构建命令

```bash
# 使用构建脚本
./script/build-script/32-docparser.build.sh

# 或手动构建（从仓库根目录）
docker build -f src/services/ruoyu.docparser/src/Dockerfile -t ruoyu.docparser:20260622 .
```

### 运行

```bash
docker run -d \
  --name ruoyu-docparser \
  --network ruoyu-net \
  -p 5013:5013 \
  -e S3_ENDPOINT=http://seaweedfs:8333 \
  -e S3_ACCESS_KEY=xxx \
  -e S3_SECRET_KEY=xxx \
  -e S3_BUCKET=documents \
  -e MINERU_DEVICE=cpu \
  ruoyu-docparser:latest
```

## Docker Compose 集成

在项目 `docker-compose.yml` 中添加：

```yaml
docparser:
  build:
    context: src/services/ruoyu.docparser
    dockerfile: src/Dockerfile
  container_name: ruoyu-docparser
  networks:
    - ruoyu-net
  ports:
    - "5013:5013"
  environment:
    - S3_ENDPOINT=http://seaweedfs:8333
    - S3_ACCESS_KEY=${S3_ACCESS_KEY}
    - S3_SECRET_KEY=${S3_SECRET_KEY}
    - S3_BUCKET=documents
    - MINERU_DEVICE=cpu
    - LOG_LEVEL=INFO
  restart: unless-stopped
```

## 构建脚本

参照现有 `script/build-script/` 的命名约定，新增：

```
script/build-script/32-docparser.build.sh
```

编号 32 紧跟现有最大编号 31。

## 资源需求

| 配置项 | CPU 模式 | GPU 模式 |
|--------|---------|---------|
| 内存 | ≥ 4GB | ≥ 8GB |
| GPU | 无 | CUDA 11.8+ |
| 磁盘 | ≥ 2GB（模型权重） | ≥ 2GB（模型权重） |
| 每进程 VRAM | — | 峰值 5GB，均值 3.5GB |

## 健康检查

```yaml
healthcheck:
  test: ["CMD", "curl", "-f", "http://localhost:5013/health"]
  interval: 30s
  timeout: 10s
  retries: 3
```
