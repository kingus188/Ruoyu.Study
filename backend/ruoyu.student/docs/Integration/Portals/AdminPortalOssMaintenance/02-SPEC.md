# AdminPortalOssMaintenance — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 维护 OSS 对象。

## 功能要求

- FR-01：管理员可查看 OSS 对象列表（按 bucket 和前缀筛选）
- FR-02：管理员可删除 OSS 对象（uploads bucket 除外）
- FR-03：管理员可移动 OSS 对象到指定 bucket
- FR-04：管理员可查询已注册的 OSS 路径（僵尸文件检测）
- FR-05：uploads bucket 的对象受保护，不能直接删除

## 验收标准

- AC-FR-01：列表查询正确返回对象信息
- AC-FR-02：删除 uploads bucket 对象时返回错误
- AC-FR-03：移动操作先复制后删除源文件

## 非功能要求

- 安全：只有管理员角色可调用这些接口
- 可观测性：所有写操作应有审计日志
