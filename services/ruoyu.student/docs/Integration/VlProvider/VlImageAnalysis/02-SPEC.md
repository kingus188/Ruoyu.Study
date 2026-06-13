# VlImageAnalysis — 详细需求规格

## 功能概述

本功能点定义 `ruoyu.student` 与 VL Provider 之间的外部集成边界：调用方向、协议契约、输入输出、降级策略和失败语义。

实现级细节（压缩策略、prompt 构造、HTTP 请求体、响应解析、重试细节、Placeholder 实现）见 [VlAnalyzer SPEC](../../VlImageAnalysis/VlAnalyzer/02-SPEC.md)。

## 功能要求（外部边界视角）

- FR-01：student 必须通过 `IUploadAnalyzer` 接口调用 VL 分析，不直接散落 gRPC 或 HTTP 调用
- FR-02：VL 分析输入为 studentId 和 imagePaths，输出为分组结果（Groups）和原始响应（RawResponse）
- FR-03：每个分组包含 imageIndices、subject（1-9）、grade（1-12）、description
- FR-04：VL 未配置（ApiKey 为空）时，上传记录在上传阶段直接标记为 UnderReview；PlaceholderUploadAnalyzer 仅在管理端手动分析（`AnalyzeUploadRecord` RPC）时返回 Skipped
- FR-05：VL 分析失败时，上传记录标记为 Failed，不破坏其他记录
- FR-06：调用超时、网络错误、服务不可用等异常需要向 Worker 暴露，便于重试或人工介入

## 验收标准

- AC-FR-01：VL 配置正确时使用 VlUploadAnalyzer
- AC-FR-02：VL 未配置时 PlaceholderUploadAnalyzer 仅用于管理端手动分析；上传和 Worker 链路直接标记为 UnderReview
- AC-FR-03：分组结果覆盖所有图片索引（或记录未覆盖的图片）
- AC-FR-04：分析失败不破坏上传记录

## 降级策略

- VL 未配置（ApiKey 为空）：上传记录在上传阶段直接标记为 UnderReview，不经过 Worker 和 IUploadAnalyzer
- Worker 处理记录时若 VL 未配置，同样直接标记为 UnderReview，不调用 IUploadAnalyzer
- PlaceholderUploadAnalyzer 仅在管理端手动分析（`AnalyzeUploadRecord` RPC）时被调用，返回 `Skipped=true`
- 分析失败（异常）时，Worker 将记录标记为 Failed

## 安全/配置边界

- API Key 不得出现在日志中
- 日志不记录图片二进制内容和完整 base64
- 配置项：ApiBaseUrl、ApiKey、Model、Temperature、RequestTimeoutSeconds、MaxRetries、RetryDelayMs
