# AdminPortalManualAnalyze — 测试说明

## 重点测试场景

- 手动触发 VL 分析返回分组结果
- 手动分析不触发错题提交
- 记录不存在时返回错误

## 建议测试层级

- 集成测试：验证 portal 到 student 的完整链路

## 关键断言

- 手动分析返回 VL 分组结果
- MistakeSubmitter 未被调用
