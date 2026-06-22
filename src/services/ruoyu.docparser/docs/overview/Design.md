# Design — 服务级架构

## 分层架构

```
┌─────────────────────────────────────────────────┐
│  Frontend (frontend/)                            │
│  Vue 3 + Vite + Element Plus                     │
│  手动上传文件 → 调用 /parse → 渲染 Markdown 结果  │
│  构建输出: wwwroot/ → FastAPI 静态文件服务        │
└───────────────┬─────────────────────────────────┘
                │ HTTP API
┌───────────────▼─────────────────────────────────┐
│  FastAPI Application (src/app/)                 │
│  main.py: ASGI 入口, 路由, 依赖注入, 静态文件     │
│  config.py: 环境变量 + 配置管理                   │
└───────────────┬─────────────────────────────────┘
                │
┌───────────────▼─────────────────────────────────┐
│  Service Layer (src/services/)                   │
│  parse_service.py: 解析编排, 格式路由,            │
│                    图片上传到 OSS                  │
└───────────────┬─────────────────────────────────┘
                │
┌───────────────▼─────────────────────────────────┐
│  Parser Layer (src/parsers/)                     │
│  base.py: 解析器抽象基类                         │
│  pdf_parser.py: PDF → Markdown (MinerU/Docling)  │
│  word_parser.py: Word → Markdown (python-docx)   │
│  ppt_parser.py: PPT → Markdown (python-pptx)     │
└───────────────┬─────────────────────────────────┘
                │
┌───────────────▼─────────────────────────────────┐
│  Models (src/models/)                            │
│  schemas.py: Pydantic 请求/响应模型               │
└─────────────────────────────────────────────────┘
```

## 技术栈

| 组件 | 技术 | 说明 |
|------|------|------|
| 框架 | FastAPI | 异步 HTTP API，自动 OpenAPI 文档 |
| 前端 | Vue 3 + Vite + Element Plus | 调试用 Web 界面，上传文件并渲染 Markdown |
| PDF 解析 | MinerU (magic-pdf) | 版面分析 + OCR + 图片裁剪 + 公式识别 → Markdown |
| Word 解析 | python-docx | 段落提取 + 图片提取 → Markdown |
| PPT 解析 | python-pptx | 幻灯片文本 + 图片提取 → Markdown |
| OCR | PaddleOCR (via MinerU) | 扫描件文字识别，支持中英文 |
| 公式识别 | UniMERNet (via MinerU) | 数学公式 → LaTeX |
| 对象存储 | boto3 (S3 兼容) | 图片文件上传到 SeaweedFS |
| 验证 | Pydantic v2 | 请求/响应模型校验 |
| 测试 | pytest + httpx | 单元测试 + API 测试 |
| 部署 | Docker + uvicorn | ASGI 服务器 |

## 关键设计决策

| 决策 | 理由 |
|------|------|
| Python 而非 .NET | 文档解析生态（MinerU/Docling/PaddleOCR）均为 Python，.NET 无对标方案；公式识别 .NET 无解 |
| Pipeline 为主，LLM 增强可选 | Pipeline 对 80%+ 教育文档足够；LLM 增强仅在复杂表格/跨页场景启用，避免幻觉和成本 |
| 无数据库 | 纯计算服务，不持久化状态，下游服务（DocRetrieval）负责存储 |
| 图片存 OSS | 图片文件上传到 SeaweedFS，Markdown 中保留 `![](oss_path)` 引用，避免服务间传递大文件 |
| FastAPI 而非 gRPC | 解析服务是 IO 密集型（文件下载+图片上传），HTTP 足够；未来如需 gRPC 可扩展 |
| 内嵌前端界面 | 参考 DocRetrieval 模式，Vue 3 构建输出到 wwwroot/，FastAPI 提供静态文件服务，方便手动调试测试，无需登录 |
