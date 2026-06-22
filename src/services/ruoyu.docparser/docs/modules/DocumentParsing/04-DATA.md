# 04-DATA — DocumentParsing 数据模型

## Pydantic 模型定义

### 请求模型

```python
class SourceType(str, Enum):
    PDF = "pdf"
    WORD = "word"
    PPT = "ppt"

class ParseRequest(BaseModel):
    file_path: str
    source_type: SourceType
    enable_ocr: bool = True
    enable_llm: bool = False
```

### 响应模型

```python
class BoundingBox(BaseModel):
    x0: float
    y0: float
    x1: float
    y1: float

class ImageRef(BaseModel):
    image_id: str
    oss_path: str
    alt_text: str = "图片"
    bbox: BoundingBox | None = None

class PageResult(BaseModel):
    page_number: int
    markdown: str
    images: list[ImageRef] = []

class ParseResponse(BaseModel):
    pages: list[PageResult]
    llm_enhanced: bool = False
```

### 健康检查模型

```python
class HealthResponse(BaseModel):
    status: str  # "ok"
    version: str
```

## 内部数据模型

### ParseResult（Parser 层内部使用）

```python
@dataclass
class ParseResult:
    pages: list[PageResult]
    temp_image_dir: str | None = None  # 临时图片目录，用于后续上传和清理
```

## 数据流转

```
ParseRequest
    │
    ▼
ParseService.parse_document()
    │
    ├─► OSS: download file_path → local temp file
    │
    ├─► Parser.parse() → ParseResult
    │       │
    │       ├─ pages[].markdown (含本地图片路径引用)
    │       └─ pages[].images[].local_path (临时文件)
    │
    ├─► OSS: upload images → oss_paths
    │
    ├─► 替换 markdown 中的本地路径 → oss_path
    │
    ├─► 清理临时文件
    │
    ▼
ParseResponse
    │
    ├─ pages[].markdown (含 OSS 图片路径引用)
    ├─ pages[].images[].oss_path
    └─ llm_enhanced
```

## 图片 OSS 路径规则

| 组成部分 | 格式 | 示例 |
|---------|------|------|
| 前缀 | `parsed_images/` | — |
| 文档标识 | `{document_id}/` | `abc123/` |
| 文件名 | `p{page}_{index}.png` | `p3_1.png` |
| 完整路径 | — | `parsed_images/abc123/p3_1.png` |

- `document_id`：从 `file_path` 中提取文件名（不含扩展名），或生成 UUID
- `page`：页码，从 1 开始
- `index`：该页中图片的序号，从 0 开始
