# VlImageAnalysis — 测试说明

## 重点测试场景（外部边界视角）

- VL 分析成功返回分组结果
- VL 未配置时使用 PlaceholderUploadAnalyzer 返回 Skipped
- VL Provider 不可用时分析失败，记录标记为 Failed
- 分析失败不影响其他记录处理

## 实现级测试场景

压缩策略、prompt 构造、HTTP 请求/响应、重试逻辑、索引过滤等测试见 [VlAnalyzer TESTS](../../VlImageAnalysis/VlAnalyzer/05-TESTS.md)。

## 建议测试层级

- 集成测试：验证 IUploadAnalyzer 接口到 VL Provider 的端到端调用
- 回归测试：验证分析失败不影响其他记录

## 关键断言

- 分组结果包含正确的 imageIndices、subject、grade
- Skipped 标记在 VL 未配置时为 true
- 分析失败后上传记录状态为 Failed
