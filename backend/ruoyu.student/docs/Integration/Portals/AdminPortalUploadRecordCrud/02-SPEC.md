# AdminPortalUploadRecordCrud — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 查看和管理上传记录。

## 功能要求

- FR-01：管理员可查看所有学生的上传记录列表（不限定 student_id）
- FR-02：管理员可删除指定上传记录
- FR-03：管理员可重置上传记录状态（从 Failed 重置为 Pending）
- FR-04：管理员可删除上传记录中的单张图片
- FR-05：管理员可执行审核后清理（CompleteUploadReview）

## 验收标准

- AC-FR-01：列表查询正确返回分页数据
- AC-FR-02：删除记录时关联指纹和 OSS 文件被清理
- AC-FR-03：重置状态后记录重新进入分析队列

## 非功能要求

- 安全：只有管理员角色可调用这些接口
- 可观测性：所有写操作应有审计日志
