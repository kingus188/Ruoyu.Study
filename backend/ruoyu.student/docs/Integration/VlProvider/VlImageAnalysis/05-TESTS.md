# VlImageAnalysis — 测试说明

## 重点测试场景

- VL 分析成功返回分组结果
- VL 未配置时使用 PlaceholderUploadAnalyzer
- 图片压缩和 base64 转换
- HTTP 4xx 错误不重试
- HTTP 5xx / 429 错误重试
- 超时重试
- JSON 解析失败返回空分组
- 无效索引和重复索引过滤

## 建议测试层级

- 单元测试：Mock HTTP 响应，验证解析和过滤逻辑
- 集成测试：验证实际 API 调用（需配置 API Key）
- 回归测试：验证分析失败不影响其他记录

## 关键断言

- 分组结果包含正确的 imageIndices
- subject 和 grade 在有效范围内
- 重试次数不超过 MaxRetries
- Skipped 标记在 VL 未配置时为 true
