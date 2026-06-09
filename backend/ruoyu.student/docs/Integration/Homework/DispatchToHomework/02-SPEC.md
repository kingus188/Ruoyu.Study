# DispatchToHomework — 详细需求规格

## 功能概述

本功能点定义 `ruoyu.student` 如何把上传分析得到的图片分组分发到 `ruoyu.homework` 创建作业条目。

## 功能要求

- FR-01：student 必须通过 gRPC 客户端调用 homework 的 `CreateHomework`
- FR-02：每次调用至少包含 `studentId`、`subject`、`grade`、`imagePaths`
- FR-03：`comments` 允许为空，但传输时必须转换为空字符串
- FR-04：调用失败时，GrpcUploadDispatcher 捕获异常并返回 false，不向上抛出
- FR-05：homework 服务不可用时，应先通过健康检查判断，避免无效调用
- FR-06：gRPC 超时、网络错误等异常需要记录日志，便于排查

## 验收标准

- AC-FR-01：调用方可以从 `IUploadDispatcher.DispatchToHomeworkAsync` 发起分发
- AC-FR-02：请求中的 `imagePaths` 数组与分析分组结果保持一致
- AC-FR-03：Homework 返回成功时，student 能拿到 `homework_id`
- AC-FR-04：Homework 返回失败或抛异常时，当前分发被记录为失败，不影响其他流程
- AC-FR-05：作业服务健康检查失败时，不发起 CreateHomework 调用

## 非功能要求

- 性能：单次 gRPC 调用应控制在合理超时窗口内
- 可观测性：日志应包含 `studentId`、`subject`、图片数量
- 兼容性：新增字段优先追加，不得破坏既有 proto 字段号
- 可靠性：不要求分布式事务，调用失败仅记录日志
