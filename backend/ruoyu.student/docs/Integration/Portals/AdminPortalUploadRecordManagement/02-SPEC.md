# AdminPortalUploadRecordManagement — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 管理上传记录和 OSS 对象。这些是后台运维和调试能力。

## 功能要求

- FR-01：管理员可通过 `GetAllUploadRecords` 查看所有学生的上传记录，支持按状态和学生筛选
- FR-02：管理员可通过 `DeleteUploadRecord` 删除上传记录，可选是否同时删除 OSS 文件
- FR-03：管理员可通过 `ResetUploadRecordStatus` 重置上传记录状态
- FR-04：管理员可通过 `AnalyzeUploadRecord` 手动触发 VL 分析，仅返回分析结果不提交错题
- FR-05：管理员可通过 `ListOssObjects` 列出指定 bucket 的 OSS 对象
- FR-06：管理员可通过 `GetRegisteredOssPaths` 获取所有已注册的 OSS 路径（用于僵尸文件检测）
- FR-07：管理员可通过 `DeleteOssObject` 删除 OSS 对象，但不能删除 uploads bucket 的对象
- FR-08：管理员可通过 `MoveOssObject` 移动 OSS 对象到其他 bucket
- FR-09：删除 OSS 对象时需同步清理关联的指纹数据

## 验收标准

- AC-FR-01：上传记录查询支持分页和筛选
- AC-FR-02：删除上传记录时 OSS 文件可选删除
- AC-FR-03：VL 分析返回分组结果但不创建错题条目
- AC-FR-04：不能删除 uploads bucket 的对象
- AC-FR-05：移动对象后源路径被删除，返回新路径
- AC-FR-06：僵尸文件可通过对比 ListOssObjects 和 GetRegisteredOssPaths 发现

## 非功能要求

- 安全：OSS 删除操作需谨慎，uploads bucket 受保护
- 性能：OSS 列表查询可能较慢，应有超时和日志
- 可观测性：所有 OSS 操作需记录日志
- 可靠性：OSS 操作失败不应破坏业务数据
