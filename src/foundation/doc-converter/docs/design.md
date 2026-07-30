# doc-converter 设计文档

> 本档为 doc-converter 服务的事实源。代码变更前必须先更新本档。

---

## 1. 概述

### 1.1 定位

doc-converter 是一个**无业务逻辑的文件格式转换基础服务**，提供 Word/Excel/PowerPoint 等 Office 文档到 PDF 的转换能力。

- **不含任何业务逻辑**：不校验用户身份、不查数据库、不记录业务数据
- **不含 ruoyu 前缀**：独立于 Ruoyu.Study 业务体系，可被任意服务调用
- **依赖 LibreOffice headless**：通过子进程调用 LibreOffice 完成转换

### 1.2 为什么独立成服务

| 维度 | 原方案（耦合在 doclibrary） | 独立服务后 |
|------|---------------------------|-----------|
| doclibrary 构建速度 | 每次构建装 LibreOffice（数百 MB） | 纯 .NET 镜像，构建快 |
| 转换服务镜像 | 无 | 构建一次，长期缓存复用 |
| 升级影响 | doclibrary 改代码要重装 LibreOffice | 互不影响 |
| 扩缩容 | 无法单独扩转换能力 | 可独立扩缩 |
| 复用性 | 仅 doclibrary 内部 | 其他服务可调用 |

### 1.3 设计原则

1. **极简**：只做格式转换，不做任何业务校验
2. **无状态**：不持久化任何数据，重启不影响
3. **同步**：HTTP 请求-响应模式，简单直接
4. **并发受限**：LibreOffice 是内存密集型，限制并发避免 OOM

---

## 2. API 设计

### 2.1 POST /convert

转换上传的 Office 文件为 PDF。

**请求**：

- Method: `POST`
- Path: `/convert`
- Content-Type: `multipart/form-data`
- Body: `file` 字段（Office 文件二进制）

**响应**：

- 成功：`200 OK`，Content-Type: `application/pdf`，Body 为 PDF 二进制流
- 失败：
  - `400 Bad Request`：未提供文件 / 文件为空
  - `500 Internal Server Error`：LibreOffice 转换失败 / 超时

**示例**：

```bash
curl -X POST http://localhost:5050/convert \
  -F "file=@document.docx" \
  -o output.pdf
```

### 2.2 GET /health

健康检查端点。

**响应**：

```json
{
  "status": "ok",
  "libreoffice": "available"
}
```

### 2.3 GET /

服务信息。

**响应**：

```json
{
  "service": "doc-converter",
  "version": "1.0.0",
  "endpoints": ["/convert", "/health"]
}
```

---

## 3. 架构

### 3.1 技术栈

- **语言**：Python 3.11
- **框架**：FastAPI + Uvicorn
- **转换引擎**：LibreOffice headless（libreoffice-writer + libreoffice-impress）
- **并发控制**：asyncio.Semaphore
- **日志**：控制台 + 可选 Loki（HTTP 推送，无额外依赖）
- **测试**：pytest + httpx

### 3.2 日志接入

doc-converter 是基础服务，**不接入 Consul**，Loki 地址通过环境变量 `LOKI_URI` 直接注入。

- 未配置 `LOKI_URI`：仅输出控制台日志，服务正常启动
- 配置了 `LOKI_URI`：同时输出控制台 + 推送到 Loki

Loki 容器（`ruoyu-loki`）与本服务同在 `ruoyu-net` 网络，容器内用 `http://ruoyu-loki:3100` 访问。日志推送用标准库 `logging.handlers.HTTPHandler`，**无额外 Python 依赖**。

日志标签：`job=doc-converter`（供 Grafana 查询过滤）。

### 3.3 调用流程

```
调用方（如 doclibrary）
   │
   │  POST /convert (multipart)
   ▼
┌──────────────────────────────┐
│  doc-converter (FastAPI)     │
│  ┌────────────────────────┐  │
│  │ Semaphore.acquire()    │  │  ← 并发限制（默认 3）
│  └──────────┬─────────────┘  │
│             │                │
│  ┌──────────▼─────────────┐  │
│  │ 写入临时文件            │  │
│  └──────────┬─────────────┘  │
│             │                │
│  ┌──────────▼─────────────┐  │
│  │ subprocess: libreoffice │  │  ← --headless --convert-to pdf
│  │   --headless ...        │  │     超时 60s
│  └──────────┬─────────────┘  │
│             │                │
│  ┌──────────▼─────────────┐  │
│  │ 读取生成的 PDF          │  │
│  └──────────┬─────────────┘  │
│             │                │
│  ┌──────────▼─────────────┐  │
│  │ 清理临时文件            │  │
│  └──────────┬─────────────┘  │
│             │                │
│  ┌──────────▼─────────────┐  │
│  │ Semaphore.release()    │  │
│  └──────────┬─────────────┘  │
│             │                │
│  返回 PDF 二进制流          │
└──────────────────────────────┘
```

### 3.3 容器部署

- 镜像：基于 `python:3.11-slim` + LibreOffice
- 端口：5050（容器内 + 宿主机映射）
- 网络：`ruoyu-net`（与业务服务同网络，容器名访问）
- 容器名：`doc-converter`

### 3.4 与 doclibrary 的集成方式

doclibrary 通过 HTTP 调用 doc-converter：

```
doclibrary (5012) ──HTTP──► doc-converter (5050)
                            └──► LibreOffice subprocess
```

- doclibrary 配置项：`Converter__BaseUrl`（默认 `http://doc-converter:5050`）
- doclibrary 的 `IFileConversionService` 实现改为 HTTP 客户端，调用 doc-converter 的 `/convert` 端点
- 原 `LibreOfficeConversionService`（本地进程调用）将被替换

> **注**：doclibrary 的代码改造属于后续独立任务，本档仅描述 doc-converter 服务本身。

---

## 4. 配置

### 4.1 环境变量

| 变量名 | 默认值 | 说明 |
|--------|--------|------|
| `PORT` | `5050` | 服务监听端口 |
| `MAX_CONCURRENCY` | `3` | 最大并发转换数 |
| `CONVERSION_TIMEOUT` | `60` | 单次转换超时（秒） |
| `LIBREOFFICE_PATH` | 自动探测 | LibreOffice 可执行文件路径 |
| `LOKI_URI` | 空（不推送） | Loki 推送地址（如 `http://ruoyu-loki:3100`），空则仅输出控制台日志 |

### 4.2 资源规划

- 单次转换内存峰值：约 200-500MB（取决于文档大小）
- 建议容器内存限制：2GB（支持 3 并发）
- 临时磁盘空间：每次转换约需 2 倍文件大小

---

## 5. 错误处理

| 场景 | HTTP 状态码 | 响应体 |
|------|------------|--------|
| 未提供文件 | 422 | FastAPI 默认校验错误（required field missing） |
| 文件名为空 | 400 | `{"error": "No file provided"}` |
| 文件内容为空 | 400 | `{"error": "Empty file"}` |
| LibreOffice 不可用 | 500 | `{"error": "LibreOffice not available"}` |
| 转换超时 | 500 | `{"error": "Conversion timed out"}` |
| 转换失败 | 500 | `{"error": "Conversion failed: <details>"}` |

---

## 6. 测试策略

### 6.1 单元测试

- `test_converter.py`：测试 LibreOffice 路径探测、命令构造、临时文件管理
- `test_api.py`：测试 API 端点（健康检查、无文件、空文件、正常转换）

### 6.2 测试原则

- 不依赖真实 LibreOffice 安装（mock subprocess 调用）
- 测试 API 行为契约，不测试 LibreOffice 本身
- 使用 pytest + httpx 的 AsyncClient

---

## 7. 维护约定

- 本档是 doc-converter 的唯一事实源
- API 变更、配置变更、架构变更必须先更新本档
- 未决架构取舍按仓库规则进入 `docs/pending-decisions.md`，不在服务内创建人工审核留存文件
