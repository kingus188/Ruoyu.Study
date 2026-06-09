# SubmitMistakeUpload — 任务拆解

## 开发任务

- [ ] 确认 `IMistakeSubmitter` 是否作为统一抽象存在
- [ ] 确认 `UploadAnalysisWorker` 是否按分组逐个提交
- [ ] 核对请求字段与 mistake proto 的一致性
- [ ] 核对 `sourceUploadId` 是否贯穿日志和调用链
- [ ] 核对调用失败后是否只影响当前分组

## 文档任务

- [ ] 在顶层 `Integration.md` 中保留该功能点入口
- [ ] 在 `KeyFlows.md` 中维持与本功能点一致的时序描述

## 验证任务

- [ ] 验证单分组成功提交
- [ ] 验证多分组部分失败不互相阻断
- [ ] 验证相同 `sourceUploadId` 重复提交的幂等表现
