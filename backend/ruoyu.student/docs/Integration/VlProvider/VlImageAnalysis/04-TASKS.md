# VlImageAnalysis — 任务拆解

## 开发任务

- [ ] 确认 `IUploadAnalyzer` 的调用入口
- [ ] 核对图片压缩参数（768px, JPEG 85）
- [ ] 核对 prompt 中的学科和年级选项
- [ ] 核对重试逻辑和错误分类
- [ ] 核对 PlaceholderUploadAnalyzer 的降级行为

## 文档任务

- [ ] 保持本功能点与 `Integration.md` 的 VL Provider 边界描述一致
- [ ] 保持本功能点与 `KeyFlows.md` 的上传分析时序一致

## 验证任务

- [ ] 验证 VL 分析成功返回分组
- [ ] 验证 VL 未配置时降级处理
- [ ] 验证重试逻辑
- [ ] 验证无效索引过滤
