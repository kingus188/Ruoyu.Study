# 02-SPEC — DocumentParsing 功能规格

## 1. POST /parse 接口规格

| 字段 | 类型 | 必填 | 默认值 | 校验规则 |
|------|------|------|--------|---------|
| file_path | string | 是 | — | 非空，合法 OSS 路径 |
| source_type | enum | 是 | — | 值域：pdf / word / ppt |
| enable_ocr | bool | 否 | true | — |
| enable_llm | bool | 否 | false | — |

### 响应

| 字段 | 类型 | 说明 |
|------|------|------|
| pages | PageResult[] | 按页码排列的解析结果 |
| llm_enhanced | bool | 是否实际使用了 LLM 增强（可能因降级为 false） |

### PageResult

| 字段 | 类型 | 说明 |
|------|------|------|
| page_number | int | 页码（从 1 开始） |
| markdown | string | 该页的 Markdown 内容 |
| images | ImageRef[] | 该页提取的图片列表 |

### ImageRef

| 字段 | 类型 | 说明 |
|------|------|------|
| image_id | string | 图片唯一标识，格式：`{doc_id}_p{page}_{index}` |
| oss_path | string | 图片在 OSS 中的完整路径 |
| alt_text | string | 图片描述文本（用于 Markdown alt 属性） |
| bbox | BoundingBox | 图片在原始页面中的位置 |

### BoundingBox

| 字段 | 类型 | 说明 |
|------|------|------|
| x0 | float | 左上角 x 坐标（pt） |
| y0 | float | 左上角 y 坐标（pt） |
| x1 | float | 右下角 x 坐标（pt） |
| y1 | float | 右下角 y 坐标（pt） |

## 2. Markdown 输出规格

### 文本

- 按阅读顺序拼接 OCR 识别的文本
- 保留原始段落结构（空行分隔）

### 图片

- 格式：`![{alt_text}]({oss_path})`
- 图片引用必须出现在 Markdown 中图片区域对应的位置
- alt_text 默认为 `图片`，如 VLM 生成描述则使用描述文本

### 公式

- 行内公式：`$latex_expression$`
- 行间公式：`$$latex_expression$$`
- LaTeX 表达式由 UniMERNet（via MinerU）识别

### 表格

- 使用 Markdown table 语法
- 复杂表格（合并单元格等）尽力转换，不保证 100% 还原

### 标题层级

- 保留原文档的标题层级
- 一级标题 → `#`，二级标题 → `##`，以此类推

## 3. 图片 OSS 存储规格

| 项目 | 规格 |
|------|------|
| 路径格式 | `parsed_images/{document_id}/p{page_number}_{figure_index}.png` |
| 文件格式 | PNG |
| document_id | 由调用方在 file_path 中隐含，或由 DocParser 生成 UUID |
| 生命周期 | 由 OSS 策略管理，DocParser 不负责清理 |

## 4. POST /parse/upload 接口规格

前端上传文件专用端点，使用 `multipart/form-data`。

### 请求

| 字段 | 类型 | 必填 | 默认值 | 校验规则 |
|------|------|------|--------|---------|
| file | UploadFile | 是 | — | 非空，扩展名 .pdf/.docx/.pptx |
| enable_ocr | bool | 否 | true | — |
| enable_llm | bool | 否 | false | — |

source_type 根据文件扩展名自动推断：
- `.pdf` → pdf
- `.docx` → word
- `.pptx` → ppt

### 响应

与 POST /parse 响应格式相同。

## 5. Web 调试界面规格

| 项目 | 规格 |
|------|------|
| 路径 | `GET /` → wwwroot/index.html |
| 框架 | Vue 3 + Vite + Element Plus |
| 认证 | 无需登录 |
| 功能 | 上传文件 → 调用 /parse/upload → 渲染 Markdown 结果 |
| Markdown 渲染 | 支持图片、公式（LaTeX）、表格 |
| 构建输出 | `frontend/` → `wwwroot/`（Vite build） |

## 6. 错误码

| HTTP 状态码 | 错误场景 | 响应体 |
|------------|---------|--------|
| 400 | OSS 文件下载失败 | `{"detail": "Failed to download file: {reason}"}` |
| 422 | 不支持的 source_type | `{"detail": "Unsupported source_type: {value}"}` |
| 500 | 解析引擎内部错误 | `{"detail": "Parse engine error: {reason}"}` |
| 500 | 图片上传 OSS 失败 | `{"detail": "Failed to upload image: {reason}"}` |
