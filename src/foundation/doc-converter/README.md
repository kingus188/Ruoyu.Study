# doc-converter

> 无业务逻辑的文档转 PDF 基础服务，基于 FastAPI + LibreOffice headless。

## 定位

- **不含业务逻辑**：不校验身份、不查数据库、不记录业务数据
- **不含 ruoyu 前缀**：独立于 Ruoyu.Study 业务体系，可被任意服务调用
- **纯粹转换**：上传 Office 文件，返回 PDF 二进制流

## 快速开始

### 构建

```bash
cd src/foundation/doc-converter
bash build.sh
```

### 启动

```bash
bash start.sh
```

### 验证

```bash
# 健康检查
curl http://localhost:5050/health
# 预期: {"status":"ok","libreoffice":"available"}

# 转换文档
curl -X POST http://localhost:5050/convert \
  -F "file=@document.docx" \
  -o output.pdf
```

## API

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | `/` | 服务信息 |
| GET | `/health` | 健康检查（含 LibreOffice 状态） |
| POST | `/convert` | 上传 Office 文件，返回 PDF |

`POST /convert` 请求为 `multipart/form-data`，字段名 `file`。

详细设计见 [docs/design.md](docs/design.md)。

## 配置

通过环境变量配置（均有默认值）：

| 变量 | 默认 | 说明 |
|------|------|------|
| `PORT` | `5050` | 服务端口 |
| `MAX_CONCURRENCY` | `3` | 最大并发转换数 |
| `CONVERSION_TIMEOUT` | `60` | 单次转换超时（秒） |
| `LIBREOFFICE_PATH` | 自动探测 | LibreOffice 路径 |
| `LOKI_URI` | `http://ruoyu-loki:3100`（start.sh 默认） | Loki 推送地址，留空则仅输出控制台日志 |

### 日志接入 Loki

doc-converter 不接入 Consul，Loki 地址通过 `LOKI_URI` 环境变量注入。start.sh 默认值 `http://ruoyu-loki:3100` 适用于 Loki 在本机 Docker `ruoyu-net` 网络内的部署场景。

- **Loki 不可达时不影响服务**：日志推送是 best-effort，失败静默丢弃
- **未配置 `LOKI_URI`**：仅输出控制台日志，服务正常启动
- **Grafana 查询**：用 `{job="doc-converter"}` 标签过滤

## 运行测试

```bash
cd src/foundation/doc-converter
pip install -r requirements.txt
pytest
```

## 目录结构

```
doc-converter/
├── README.md              ← 当前文件
├── docs/
│   └── design.md          ← 设计文档（事实源）
├── app/
│   ├── __init__.py
│   ├── main.py            ← FastAPI 应用 + 端点
│   ├── converter.py       ← LibreOffice 转换封装
│   └── config.py          ← 配置
├── tests/
│   ├── test_converter.py  ← 转换逻辑测试
│   └── test_api.py        ← API 端点测试
├── Dockerfile
├── build.sh               ← 独立构建脚本
├── start.sh               ← 独立启动脚本
├── requirements.txt
└── pytest.ini
```

## 与 Ruoyu.Study 的关系

- 部署在 `ruoyu-net` Docker 网络，容器名 `doc-converter`
- 被 `doclibrary` 服务通过 HTTP 调用（替代原内嵌的 LibreOffice 进程调用）
- doclibrary 配置键：`FileConversionService:Url`（通过 Consul KV `service-endpoints.json` 注入，值为 `http://doc-converter:5050`）
- doclibrary 的 `RemoteFileConversionService` 通过 `HttpClient` 调用 `POST /convert` 端点
