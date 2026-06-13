# AdminPortalManualAnalyze — 设计说明

## 交互双方

- 调用方：`admin_portal`（OssUploadRecordController 的 analyze 端点）
- 被调用方：`ruoyu.student`（StudentManagementGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `ruoyu.student` 调用 VlAnalyzer 执行分析，但跳过 MistakeIntegration

## 数据流

1. 管理员选择上传记录
2. portal 调用 `ManualAnalyzeUpload`
3. student 调用 VlAnalyzer 执行分析
4. 返回分析结果（不提交到 Mistake 服务）

## 错误处理

- 参数校验失败：返回 `InvalidArgument`
- 记录不存在：返回 `NotFound`
- VL 分析失败：返回分析错误信息

## 边界决策

- 手动分析与自动分析的区别：不触发 MistakeIntegration
- 手动分析仅供调试，不改变记录状态
