# Requirements — 服务级需求

> 本文件是需求摘要入口。详细功能需求见 [modules/](../modules/README.md) 目录。

## 功能需求

### 文档解析

| 编号 | 需求 | 详见 |
|------|------|------|
| FR-01 | PDF 解析：将 PDF 文档转换为 Markdown + 图片文件，支持版面分析、OCR、公式识别、图片裁剪 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-02 | Word 解析：将 .docx 文档转换为 Markdown + 图片文件 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-03 | PPT 解析：将 .pptx 文档转换为 Markdown + 图片文件 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-04 | 图片提取：自动识别文档中的图片区域，裁剪保存到 OSS，Markdown 中保留引用 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-05 | 公式识别：将数学公式区域识别为 LaTeX 表达式，嵌入 Markdown | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-06 | 扫描件 OCR：对扫描版 PDF 启用 OCR 识别文字 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |

### API 服务

| 编号 | 需求 | 详见 |
|------|------|------|
| FR-07 | 解析接口：接收文件路径和类型，返回 Markdown + 图片列表 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |
| FR-08 | 健康检查：提供 /health 端点 | [DocumentParsing](../modules/DocumentParsing/01-FEATURE.md) |

## 非功能需求

| 编号 | 需求 |
|------|------|
| NFR-01 | PDF 解析速度：Pipeline 模式 ≤ 3s/页（CPU），LLM 增强模式 ≤ 10s/页 |
| NFR-02 | 图片裁剪精度：图片区域 bbox 与视觉边界误差 ≤ 5px |
| NFR-03 | 公式识别准确率：LaTeX 输出与原文一致率 ≥ 90%（标准数学公式） |
| NFR-04 | 服务无状态：不依赖数据库，纯计算服务 |
| NFR-05 | 支持 HTTP API（端口 5013），未来可扩展 gRPC |
| NFR-06 | Docker 部署，加入 ruoyu-net 网络 |
