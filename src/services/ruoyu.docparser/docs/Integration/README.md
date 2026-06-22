# Integration — 外部系统交互

## 集成关系总览

```
                    ┌──────────────────┐
                    │  DocRetrieval    │
                    │  (.NET, gRPC)    │
                    └────────┬─────────┘
                             │ HTTP :5013
                             ▼
                    ┌──────────────────┐
                    │  DocParser       │
                    │  (Python, HTTP)  │
                    └────────┬─────────┘
                             │ S3 API
                             ▼
                    ┌──────────────────┐
                    │  SeaweedFS       │
                    │  (S3 :8333)      │
                    └──────────────────┘
```

## 与 DocRetrieval 的集成

### 调用方式

DocRetrieval 通过 HTTP 调用 DocParser：

```csharp
// DocRetrieval 侧（.NET）
var response = await _httpClient.PostAsJsonAsync("http://ruoyu-docparser:5013/parse", new
{
    file_path = document.OssPath,
    source_type = document.SourceType,  // "pdf" / "word" / "ppt"
    enable_ocr = true,
    enable_llm = false
});

var result = await response.Content.ReadFromJsonAsync<ParseResponse>();
```

### DocRetrieval 需要的改造

| 改造点 | 当前 | 改为 |
|--------|------|------|
| DocumentParserService | 本地 PdfPig 解析 | 调 DocParser HTTP API |
| ParsedSegment.Text | 纯文本 | Markdown 内容 |
| LLM 分段 prompt | 纯文本分段 | Markdown 分段（图片引用不可拆分） |
| 图片引用 | 无 | 新增 ImageRef 模型 |

### 数据流转

```
DocRetrieval                    DocParser                     SeaweedFS
     │                              │                            │
     │ 1. 上传文件到 OSS             │                            │
     │──────────────────────────────────────────────────────────►│
     │                              │                            │
     │ 2. POST /parse(file_path)    │                            │
     │─────────────────────────────►│                            │
     │                              │ 3. 下载源文件               │
     │                              │───────────────────────────►│
     │                              │                            │
     │                              │ 4. 解析 → Markdown + 图片  │
     │                              │ 5. 上传图片到 OSS           │
     │                              │───────────────────────────►│
     │                              │                            │
     │ 6. 返回 ParseResponse        │                            │
     │◄─────────────────────────────│                            │
     │                              │                            │
     │ 7. LLM 分段 (Markdown)       │                            │
     │ 8. 存储段落到 DB + 索引       │                            │
```

## 与 SeaweedFS 的集成

### S3 配置

| 配置项 | 值 |
|--------|---|
| Endpoint | `http://seaweedfs:8333`（Docker）/ `http://localhost:8333`（本地） |
| Bucket | `documents` |
| Path style | true（SeaweedFS 需要 path-style 访问） |

### 读取操作

- 从 `documents` bucket 下载源文件：`GET /documents/{file_path}`

### 写入操作

- 向 `documents` bucket 上传裁剪图片：`PUT /documents/parsed_images/{doc_id}/p{page}_{index}.png`

## 与其他服务的集成（未来）

| 服务 | 潜在用途 |
|------|---------|
| Homework | 批改时需要查看题目配图 |
| QuestionBank | 录题时提取图片和公式 |
