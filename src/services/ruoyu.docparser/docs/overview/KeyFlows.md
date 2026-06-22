# KeyFlows — 关键业务流程

## 1. 文档解析（PDF → Markdown + 图片）

```
  DocRetrieval         DocParser              SeaweedFS          MinerU/Docling
       │                    │                      │                    │
       │ POST /parse        │                      │                    │
       │ (file_path, type)  │                      │                    │
       │───────────────────►│                      │                    │
       │                    │                      │                    │
       │                    │ Download(file_path)   │                    │
       │                    │─────────────────────►│                    │
       │                    │     file stream       │                    │
       │                    │◄─────────────────────│                    │
       │                    │                      │                    │
       │                    │ Parse PDF             │                    │
       │                    │──────────────────────────────────────────►│
       │                    │                      │                    │
       │                    │                      │   版面分析          │
       │                    │                      │   OCR              │
       │                    │                      │   图片裁剪          │
       │                    │                      │   公式识别 → LaTeX  │
       │                    │                      │   组装 Markdown     │
       │                    │                      │                    │
       │                    │  Markdown + images   │                    │
       │                    │◄──────────────────────────────────────────│
       │                    │                      │                    │
       │                    │ Upload images to OSS  │                    │
       │                    │─────────────────────►│                    │
       │                    │     oss_paths        │                    │
       │                    │◄─────────────────────│                    │
       │                    │                      │                    │
       │                    │ 清理临时图片文件       │                    │
       │                    │                      │                    │
       │  Response          │                      │                    │
       │  {pages: [{        │                      │                    │
       │    markdown,       │                      │                    │
       │    images: [...]   │                      │                    │
       │  }]}               │                      │                    │
       │◄───────────────────│                      │                    │
```

**触发条件**：DocRetrieval 的 IngestionWorker 调用 DocParser 解析文档
**参与服务**：DocRetrieval → DocParser → SeaweedFS
**数据流转**：OSS 源文件 → MinerU 解析 → Markdown(内存) + 图片(OSS) → 返回给调用方

---

## 2. LLM 增强解析（可选路径）

```
  DocRetrieval         DocParser              MinerU              LLM API
       │                    │                    │                    │
       │ POST /parse        │                    │                    │
       │ (enable_llm=true)  │                    │                    │
       │───────────────────►│                    │                    │
       │                    │                    │                    │
       │                    │ Pipeline 解析       │                    │
       │                    │───────────────────►│                    │
       │                    │  基础 Markdown      │                    │
       │                    │◄───────────────────│                    │
       │                    │                    │                    │
       │                    │ LLM 后处理修正      │                    │
       │                    │────────────────────────────────────────►│
       │                    │                    │  修正后 Markdown    │
       │                    │◄────────────────────────────────────────│
       │                    │                    │                    │
       │  Response          │                    │                    │
       │  (llm_enhanced=true)│                    │                    │
       │◄───────────────────│                    │                    │
```

**触发条件**：调用方设置 `enable_llm=true`，适用于含复杂表格/跨页内容的文档
**降级**：LLM 调用失败时回退到 Pipeline 输出，响应中标记 `llm_enhanced: false`
