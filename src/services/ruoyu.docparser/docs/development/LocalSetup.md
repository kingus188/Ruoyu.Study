# LocalSetup — 本地开发环境搭建

## 前置条件

| 依赖 | 版本 | 说明 |
|------|------|------|
| Python | 3.11+ | 推荐 3.12 |
| pip / uv | 最新 | 包管理 |
| SeaweedFS | — | 本地运行或使用 MockS3 (端口 8333) |

## 搭建步骤

### 1. 克隆并进入项目

```bash
cd src/services/ruoyu.docparser
```

### 2. 创建虚拟环境

```bash
python -m venv .venv
# Windows
.venv\Scripts\activate
# Linux/macOS
source .venv/bin/activate
```

### 3. 安装依赖

```bash
pip install -e ".[dev]"
```

### 4. 安装 MinerU 模型权重

MinerU 首次运行时自动下载模型权重到 `~/.cache/huggingface/`。
如需离线使用，提前下载模型文件并配置 `MINERU_MODEL_DIR` 环境变量。

### 5. 配置环境变量

```bash
cp .env.example .env
# 编辑 .env 填入 S3 配置等
```

### 6. 启动开发服务器

```bash
uvicorn src.app.main:app --reload --port 5013
```

### 7. 验证

```bash
curl http://localhost:5013/health
# 预期: {"status":"ok","version":"0.1.0"}
```

## 运行测试

```bash
# 全部测试
pytest

# 仅单元测试（不需要 MinerU 模型）
pytest -m "not integration"

# 仅 API 测试
pytest src/tests/test_api.py

# 带覆盖率
pytest --cov=src --cov-report=html
```

## 常见问题

### MinerU 模型下载慢

设置 HuggingFace 镜像：
```bash
export HF_ENDPOINT=https://hf-mirror.com
```

### SeaweedFS 连接失败

确认 SeaweedFS 或 MockS3 正在运行：
```bash
# 使用项目已有的 MockS3
./script/env-script/03-seaweedfs/start.sh
```
