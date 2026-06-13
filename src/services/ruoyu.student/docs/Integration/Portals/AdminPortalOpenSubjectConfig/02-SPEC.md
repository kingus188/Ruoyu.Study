# AdminPortalOpenSubjectConfig — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 为学生配置开放学科和有效期。

## 功能要求

- FR-01：管理员可通过 `SetStudentOpenSubjects` 批量设置开放学科及有效期
- FR-02：开放学科日期校验：结束日期不能早于开始日期
- FR-03：科目编号范围 1–9，超出范围返回 `INVALID_ARGUMENT`
- FR-04：传入空列表时清空该学生所有开放科目

## 验收标准

- AC-FR-01：设置成功后返回 `BoolResponse { Success = true }`
- AC-FR-02：日期无效时返回 `InvalidArgument`
- AC-FR-03：科目编号越界时返回 `InvalidArgument`

## 非功能要求

- 安全：只有管理员角色可调用这些接口
- 可观测性：设置操作应有审计日志
- 兼容性：新增字段追加，不破坏既有字段号
