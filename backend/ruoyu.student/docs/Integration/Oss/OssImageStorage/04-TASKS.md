# OssImageStorage — 任务拆解

## 开发任务

- [ ] 确认 `IOssService` 的所有调用点
- [ ] 核对 staging 到最终路径的迁移逻辑
- [ ] 核对 FingerprintCleanupWorker 的保留策略配置
- [ ] 核对 uploads bucket 的保护机制
- [ ] 核对 OSS 删除失败时的补偿策略

## 文档任务

- [ ] 保持本功能点与 `DataOwnership.md` 的 OSS 数据归属描述一致
- [ ] 保持本功能点与 `Integration.md` 的 OSS 边界描述一致

## 验证任务

- [ ] 验证上传图片到 OSS
- [ ] 验证从 OSS 下载图片
- [ ] 验证删除 OSS 文件
- [ ] 验证 uploads bucket 保护
- [ ] 验证定期清理逻辑
