# Integration — 集成矩阵

## 集成总表

| 目标 | 协议 | 方向 | 用途 | 降级策略 |
|------|------|------|------|---------|
| **DocRetrieval** | HTTP | 入 | 调用解析 API | 无降级（同步返回结果） |
| **其他服务** | HTTP | 入 | 调用解析 API | 无降级 |
| **SeaweedFS** | S3 | 出 | 图片文件上传 | 上传失败时返回错误，调用方可重试 |

## HTTP API（入方向）

### 解析端点

| 方法 | 路径 | 说明 |
|------|------|------|
| POST | `/parse` | 解析文档（传入 OSS 路径），返回 Markdown + 图片列表 |
| POST | `/parse/upload` | 上传文件并解析（前端用，multipart/form-data） |
| GET | `/health` | 健康检查 |
| GET | `/` | Web 调试界面 |

### POST /parse 请求

```json
{
  "file_path": "documents/2024/abc123.pdf",
  "source_type": "pdf",
  "enable_ocr": true,
  "enable_llm": false
}
```

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| file_path | string | 是 | OSS 中的文件路径 |
| source_type | string | 是 | 文件类型：pdf / word / ppt |
| enable_ocr | bool | 否 | 是否启用 OCR（扫描件），默认 true |
| enable_llm | bool | 否 | 是否启用 LLM 增强（复杂表格），默认 false |

### POST /parse 响应

```json
{
  "pages": [
    {
      "page_number": 1,
      "markdown": "## 第一章 几何基础\n\n如图所示，三角形ABC中...\n\n![几何配图](images/doc123_p1_fig1.png)\n\n求证：$\\angle A = \\angle B$\n",
      "images": [
        {
          "image_id": "doc123_p1_fig1",
          "oss_path": "parsed_images/doc123/p1_fig1.png",
          "alt_text": "几何配图",
          "bbox": {
            "x0": 100,
            "y0": 200,
            "x1": 400,
            "y1": 500
          }
        }
      ]
    }
  ]
}
```

### POST /parse/upload 请求

前端上传文件专用端点，使用 `multipart/form-data`：

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| file | file | 是 | 上传的文件（PDF/Word/PPT） |
| enable_ocr | bool | 否 | 是否启用 OCR，默认 true |
| enable_llm | bool | 否 | 是否启用 LLM 增强，默认 false |

source_type 根据文件扩展名自动推断（.pdf → pdf, .docx → word, .pptx → ppt）。

### POST /parse/upload 响应

与 POST /parse 响应格式相同。

## 失败语义

### OSS 下载失败
- DocParser 从 OSS 下载源文件失败：返回 HTTP 400，错误信息包含具体原因

### 图片上传 OSS 失败
- 裁剪后的图片上传到 OSS 失败：返回 HTTP 500，调用方可重试

### 解析引擎失败
- MinerU/Docling 内部错误：返回 HTTP 500，错误信息包含具体原因
- 不支持的文件类型：返回 HTTP 422

### LLM 增强失败
- LLM 调用超时或返回异常：降级为 Pipeline 输出，响应中标记 `llm_enhanced: false`
