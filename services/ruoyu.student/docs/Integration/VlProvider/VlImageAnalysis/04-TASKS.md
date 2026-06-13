# VlImageAnalysis — 任务拆解

## 开发任务

- [x] 确认 `IUploadAnalyzer` 的调用入口与 Worker 的衔接（已确认：UploadAnalysisWorker 在 ProcessRecordAsync 中通过 DI 获取 IUploadAnalyzer 并调用 AnalyzeAsync）
- [x] 核对 VL Provider 配置项（已确认：VlAnalyzerOptions 含 ApiKey, ApiBaseUrl, Model, Temperature, RequestTimeoutSeconds, MaxRetries, RetryDelayMs, IsConfigured）
- [x] 核对 PlaceholderUploadAnalyzer 的降级行为（已确认：返回 Skipped=true, Groups=空列表；仅用于管理端手动分析 RPC）
- [x] 核对分析失败后 Worker 的状态标记逻辑（已确认：异常时调 MarkFailedAsync，正常完成调 MarkUnderReviewAsync）

## 文档任务

- [ ] 保持本功能点与 `Integration.md` 的 VL Provider 边界描述一致
- [ ] 保持本功能点与 `KeyFlows.md` 的上传分析时序一致
- [ ] 确保本功能点只描述外部边界，实现细节引用 [VlAnalyzer 内部文档](../../VlImageAnalysis/VlAnalyzer/01-FEATURE.md)

## 验证任务

- [ ] 验证 VL 分析成功返回分组
- [ ] 验证 VL 未配置时降级处理
- [ ] 验证分析失败不破坏上传记录
