# AdminPortalUploadRecordManagement — 任务拆解

## 开发任务

- [ ] 确认 admin_portal 的上传记录管理页面调用了哪些接口
- [ ] 核对 `AnalyzeUploadRecord` 是否只返回分析结果不提交错题
- [ ] 核对 `DeleteOssObject` 对 uploads bucket 的保护逻辑
- [ ] 核对 `MoveOssObject` 的先复制后删除策略
- [ ] 核对僵尸文件检测的对比逻辑

## 文档任务

- [ ] 保持本功能点与 `DataOwnership.md` 的 OSS 数据归属描述一致
- [ ] 保持本功能点与 `Integration.md` 的 OSS 边界描述一致

## 验证任务

- [ ] 验证上传记录查询和筛选
- [ ] 验证手动 VL 分析不提交错题
- [ ] 验证 OSS 对象删除和移动
- [ ] 验证 uploads bucket 保护
