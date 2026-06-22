# 03-DESIGN — DocumentParsing 模块设计

## 模块架构

```
┌──────────────────────────────────────────────────────────────┐
│  FastAPI Router (app/main.py)                                │
│  POST /parse → parse_service.parse_document()                │
│  GET  /health → health_check()                               │
└──────────────────────────┬───────────────────────────────────┘
                           │
┌──────────────────────────▼───────────────────────────────────┐
│  ParseService (services/parse_service.py)                     │
│                                                              │
│  1. 从 OSS 下载源文件                                        │
│  2. 根据 source_type 路由到对应 Parser                        │
│  3. 调用 Parser.parse() 获取 Markdown + 临时图片             │
│  4. 将图片上传到 OSS                                         │
│  5. 替换 Markdown 中的本地图片路径为 OSS 路径                 │
│  6. 清理临时文件                                             │
│  7. 组装响应                                                 │
└──────────────────────────┬───────────────────────────────────┘
                           │
          ┌────────────────┼────────────────┐
          ▼                ▼                ▼
┌─────────────────┐ ┌──────────────┐ ┌──────────────┐
│ PdfParser       │ │ WordParser   │ │ PptParser    │
│ (parsers/       │ │ (parsers/    │ │ (parsers/    │
│  pdf_parser.py) │ │  word_parser)│ │  ppt_parser) │
│                 │ │              │ │              │
│ MinerU/Docling  │ │ python-docx  │ │ python-pptx  │
└─────────────────┘ └──────────────┘ └──────────────┘
```

## Parser 抽象基类

```python
class BaseParser(ABC):
    @abstractmethod
    async def parse(self, file_path: str, enable_ocr: bool, enable_llm: bool) -> ParseResult:
        """Parse document and return Markdown + images."""
        ...

@dataclass
class ParseResult:
    pages: list[PageResult]

@dataclass
class PageResult:
    page_number: int
    markdown: str
    images: list[ImageRef]
```

## PdfParser 详细设计

### 依赖

- `magic-pdf` (MinerU)：版面分析 + OCR + 图片裁剪 + 公式识别
- 备选：`docling` (IBM)，当 MinerU 不可用时降级

### 处理流程

```
1. 调用 MinerU API 解析 PDF
   → 输入：PDF 文件路径
   → 输出：每页的 Markdown + 裁剪的图片文件

2. MinerU 内部流程：
   a. 版面分析（DocLayout-YOLO）→ 区域分类 + bbox
   b. 文本区域 → PaddleOCR → 纯文本
   c. 图片区域 → 裁剪保存为 PNG
   d. 公式区域 → UniMERNet → LaTeX
   e. 表格区域 → TableMaster → Markdown table
   f. 按阅读顺序组装 Markdown

3. 后处理：
   a. 读取 MinerU 输出的 Markdown 和图片
   b. 为每个图片生成 image_id 和 oss_path
   c. 替换 Markdown 中的图片路径
```

### MinerU 配置

```python
# MinerU 使用 magic-pdf 命令行或 Python API
# 配置文件：magic-pdf.json
{
    "device-mode": "cpu",        # cpu / cuda
    "layout-config": {
        "model": "doclayout_yolo"
    },
    "formula-config": {
        "mfd_model": "yolo_v8_mfd",
        "mfr_model": "unimernet_small",
        "enable": true
    },
    "table-config": {
        "model": "tablemaster",
        "enable": true,
        "max_time": 400
    },
    "ocr-config": {
        "enable": true
    }
}
```

## WordParser 详细设计

### 依赖

- `python-docx`：读取 .docx 文件

### 处理流程

```
1. 读取 .docx 文件
2. 遍历文档元素（段落、表格、图片）：
   a. 段落 → 保留格式，转为 Markdown 文本
   b. 标题 → 根据样式转为 # / ## / ###
   c. 图片 → 提取保存为 PNG，生成 ImageRef
   d. 表格 → 转为 Markdown table
3. 按文档顺序组装 Markdown
```

### 注意事项

- Word 中的内联图片和浮动图片都需要处理
- 图片格式可能是 EMF/WMF，需转换为 PNG
- 嵌入对象（OLE）不处理，跳过

## PptParser 详细设计

### 依赖

- `python-pptx`：读取 .pptx 文件

### 处理流程

```
1. 读取 .pptx 文件
2. 逐页遍历幻灯片：
   a. 提取所有 shape 的文本
   b. 提取图片 shape，保存为 PNG
   c. 每页幻灯片转为一个 Markdown section（## 幻灯片 N）
3. 组装 Markdown
```

## LLM 增强设计

### 触发条件

- 调用方设置 `enable_llm=true`

### 处理流程

```
1. Pipeline 正常解析 → 基础 Markdown
2. 将基础 Markdown 发送给 LLM API
3. Prompt：
   "以下是一份文档的 Markdown 解析结果，请修正以下问题：
   1. 跨页表格的合并
   2. 内联公式格式修正
   3. 表格格式的优化
   不要添加原文中不存在的内容。返回修正后的 Markdown。"
4. 接收 LLM 响应，替换基础 Markdown
```

### 降级策略

- LLM 调用超时（>30s）→ 使用 Pipeline 输出
- LLM 返回异常 → 使用 Pipeline 输出
- 降级时响应中 `llm_enhanced: false`
