# 05-TEST — DocumentParsing 测试策略

## 测试分层

| 层级 | 框架 | 范围 |
|------|------|------|
| 单元测试 | pytest | Parser 逻辑、Markdown 组装、图片路径替换 |
| API 测试 | pytest + httpx | FastAPI 端点请求/响应 |
| 集成测试 | pytest | 真实 PDF/Word/PPT 文件解析（需 MinerU 模型） |

## 单元测试

### PdfParser 测试

| 用例 | 输入 | 预期 |
|------|------|------|
| 正常 PDF 解析 | 含文本+图片+公式的 PDF | 返回 Markdown + 图片列表 |
| 扫描件 PDF | 纯扫描件 PDF（无文本层） | enable_ocr=true 时返回 OCR 文本 |
| 空白页 PDF | 空白页 | 返回空 Markdown |
| 多页 PDF | 3 页 PDF | 返回 3 个 PageResult |

### WordParser 测试

| 用例 | 输入 | 预期 |
|------|------|------|
| 纯文本 Word | 含段落的 .docx | 返回 Markdown 文本 |
| 含图片 Word | 含嵌入图片的 .docx | 图片提取 + Markdown 引用 |
| 含表格 Word | 含表格的 .docx | Markdown table |

### PptParser 测试

| 用例 | 输入 | 预期 |
|------|------|------|
| 纯文本 PPT | 含文本的 .pptx | 返回 Markdown section |
| 含图片 PPT | 含图片的 .pptx | 图片提取 + Markdown 引用 |

### ParseService 测试

| 用例 | 输入 | 预期 |
|------|------|------|
| 图片路径替换 | 本地路径 → OSS 路径 | Markdown 中路径已替换 |
| 不支持的 source_type | source_type="excel" | 返回 422 |
| OSS 下载失败 | 不存在的 file_path | 返回 400 |
| LLM 降级 | LLM 超时 | 返回 Pipeline 输出，llm_enhanced=false |

## API 测试

| 用例 | 请求 | 预期 |
|------|------|------|
| 正常解析 | POST /parse, source_type=pdf | 200 + ParseResponse |
| 缺少必填字段 | POST /parse, 无 file_path | 422 |
| 健康检查 | GET /health | 200 + {"status": "ok"} |

## 测试文件

```
src/tests/
├── conftest.py              # 公共 fixture（测试文件路径、mock OSS）
├── test_pdf_parser.py       # PdfParser 单元测试
├── test_word_parser.py      # WordParser 单元测试
├── test_ppt_parser.py       # PptParser 单元测试
├── test_parse_service.py    # ParseService 单元测试
└── test_api.py              # FastAPI 端点测试
```

## 测试数据

```
src/tests/data/
├── sample.pdf               # 含文本+图片+公式的 PDF
├── scanned.pdf              # 扫描件 PDF
├── sample.docx              # 含文本+图片+表格的 Word
└── sample.pptx              # 含文本+图片的 PPT
```
