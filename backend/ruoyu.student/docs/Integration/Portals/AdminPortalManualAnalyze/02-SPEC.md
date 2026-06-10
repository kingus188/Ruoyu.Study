# AdminPortalManualAnalyze — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 手动触发 VL 图片分析。

## 功能要求

- FR-01：管理员可对指定上传记录调用 `ManualAnalyzeUpload` 触发 VL 分析
- FR-02：手动分析仅返回分析结果，不自动提交错题到 Mistake 服务
- FR-03：记录不存在时返回错误

## 验收标准

- AC-FR-01：手动分析返回 VL 分组结果
- AC-FR-02：手动分析不触发 MistakeIntegration

## 非功能要求

- 安全：只有管理员角色可调用此接口
- 可观测性：手动分析操作应有审计日志
