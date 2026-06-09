# VlImageAnalysis — 详细需求规格

## 功能概述

本功能点定义 `ruoyu.student` 如何调用 VL Provider 对上传图片进行智能分组分析。

## 功能要求

- FR-01：student 必须通过 `IUploadAnalyzer` 接口调用 VL 分析
- FR-02：VL 分析输入为 studentId 和 imagePaths，输出为分组结果（Groups）和原始响应（RawResponse）
- FR-03：每个分组包含 imageIndices、subject（1-9）、grade（1-12）、description
- FR-04：图片在发送前需压缩（长边不超过 768px，JPEG 质量 85）
- FR-05：请求使用 OpenAI 兼容的 chat/completions API 格式
- FR-06：请求支持重试，最多 MaxRetries 次，重试间隔递增
- FR-07：4xx 错误（非 429）不重试，直接抛异常
- FR-08：5xx 和 429 错误触发重试
- FR-09：VL 未配置（ApiKey 为空）时使用 PlaceholderUploadAnalyzer，分析结果为 Skipped
- FR-10：分析结果中无效的索引和重复索引应被过滤

## 验收标准

- AC-FR-01：VL 配置正确时使用 VlUploadAnalyzer
- AC-FR-02：VL 未配置时使用 PlaceholderUploadAnalyzer
- AC-FR-03：分组结果覆盖所有图片索引（或记录未覆盖的图片）
- AC-FR-04：无效 subject/grade 被修正为默认值
- AC-FR-05：重试逻辑正确处理各类 HTTP 错误

## 非功能要求

- 性能：单次分析应在 RequestTimeoutSeconds 内完成
- 可观测性：日志包含 studentId、图片数量、分析结果摘要
- 可靠性：分析失败不破坏上传记录
- 安全：API Key 不应出现在日志中
