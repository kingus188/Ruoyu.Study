# OssImageStorage — 测试说明

## 重点测试场景

- 上传图片到 OSS 并验证可下载
- 从 OSS 下载图片用于 VL 分析
- 删除已消费图片
- uploads bucket 删除被拒绝
- FingerprintCleanupWorker 定期清理
- OSS 删除失败时不破坏业务数据
- LocalFileOssService 开发环境替代

## 建议测试层级

- 单元测试：Mock IOssService，验证业务逻辑
- 集成测试：验证 S3OssService 的实际上传下载
- 回归测试：验证清理 Worker 不误删有效文件

## 关键断言

- 上传后可下载
- 删除后不可下载
- uploads bucket 对象可被删除（当前未做 bucket 级保护）
- 业务数据与 OSS 状态一致
