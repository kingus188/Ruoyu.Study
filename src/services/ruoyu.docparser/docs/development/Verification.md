# Verification — 开发验证清单

## 本地验证

### 1. 环境验证

- [ ] Python 3.11+ 已安装
- [ ] 依赖已安装（`pip install -e ".[dev]"`）
- [ ] SeaweedFS / MockS3 可访问
- [ ] MinerU 模型权重已下载

### 2. 服务启动验证

- [ ] `uvicorn src.app.main:app --port 5013` 启动无报错
- [ ] `GET /health` 返回 `{"status":"ok","version":"0.1.0"}`
- [ ] `GET /docs` 可访问 OpenAPI 文档

### 3. PDF 解析验证

- [ ] 含文本的 PDF → 返回 Markdown 文本
- [ ] 含图片的 PDF → 图片裁剪保存到 OSS，Markdown 中有引用
- [ ] 含公式的 PDF → LaTeX 表达式嵌入 Markdown
- [ ] 扫描件 PDF（enable_ocr=true）→ OCR 文本正确
- [ ] 多页 PDF → 返回多个 PageResult

### 4. Word 解析验证

- [ ] 含段落的 .docx → Markdown 文本
- [ ] 含图片的 .docx → 图片提取 + Markdown 引用
- [ ] 含表格的 .docx → Markdown table

### 5. PPT 解析验证

- [ ] 含文本的 .pptx → Markdown section
- [ ] 含图片的 .pptx → 图片提取 + Markdown 引用

### 6. 错误处理验证

- [ ] 不存在的 file_path → HTTP 400
- [ ] 不支持的 source_type → HTTP 422
- [ ] 缺少必填字段 → HTTP 422

### 7. LLM 增强验证（可选）

- [ ] enable_llm=true → LLM 修正后的 Markdown
- [ ] LLM 超时 → 降级为 Pipeline 输出，llm_enhanced=false

## Docker 验证

- [ ] `docker build -f src/Dockerfile -t ruoyu-docparser:latest .` 构建成功
- [ ] 容器启动后 `/health` 返回正常
- [ ] 容器加入 ruoyu-net 网络
- [ ] DocRetrieval 可通过 `http://ruoyu-docparser:5013/parse` 调用

## 集成验证

- [ ] DocRetrieval 调用 DocParser 解析 PDF → 获取 Markdown + 图片
- [ ] DocRetrieval LLM 分段使用 Markdown 内容 → 分段结果正确
- [ ] 图片在 OSS 中可访问
