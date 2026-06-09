# VlImageAnalysis — 任务拆解

## 开发任务

- [ ] 确认 `IUploadAnalyzer` 的调用入口与 Worker 的衔接
- [ ] 核对 VL Provider 配置项（ApiBaseUrl, ApiKey, Model 等）
- [ ] 核对 PlaceholderUploadAnalyzer 的降级行为
- [ ] 核对分析失败后 Worker 的状态标记逻辑

## 文档任务

- [ ] 保持本功能点与 `Integration.md` 的 VL Provider 边界描述一致
- [ ] 保持本功能点与 `KeyFlows.md` 的上传分析时序一致
- [ ] 确保本功能点只描述外部边界，实现细节引用 [VlAnalyzer 内部文档](../../VlImageAnalysis/VlAnalyzer/01-FEATURE.md)

## 验证任务

- [ ] 验证 VL 分析成功返回分组
- [ ] 验证 VL 未配置时降级处理
- [ ] 验证分析失败不破坏上传记录
