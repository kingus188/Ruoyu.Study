# AdminPortalUploadRecordManagement — 设计说明

## 目录位置

```text
backend/ruoyu.student/docs/Integration/Portals/AdminPortalUploadRecordManagement/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`admin_portal`
- 被调用方：`ruoyu.student`
- 协议：gRPC（StudentManagementGrpcService + StudentLearningGrpcService）
- 辅助基础设施：OSS / SeaweedFS、VL Provider

## 推荐实现边界

- `admin_portal` 负责管理员认证和操作界面
- `ruoyu.student` 负责上传记录和 OSS 对象的管理操作
- VL 分析由 student 调用 VL Provider，结果仅返回不提交

## 数据流

1. 管理员查看上传记录：portal 调用 `GetAllUploadRecords`
2. 管理员手动分析：portal 调用 `AnalyzeUploadRecord`，student 调用 VL Provider，返回结果
3. 管理员删除记录：portal 调用 `DeleteUploadRecord`
4. 管理员查看 OSS：portal 调用 `ListOssObjects` 和 `GetRegisteredOssPaths`
5. 管理员清理僵尸文件：portal 调用 `DeleteOssObject`
6. 管理员移动对象：portal 调用 `MoveOssObject`

## 错误处理

- 不存在的记录：返回 `NotFound` 或 `success = false`
- VL 分析失败：返回 `success = false`，包含错误信息
- OSS 删除 uploads bucket：返回 `InvalidArgument`
- OSS 操作失败：返回 `Internal` 或 `success = false`

## 边界决策

- 手动 VL 分析不自动提交错题，仅返回分析结果
- uploads bucket 的对象受保护，不能直接删除
- OSS 移动采用先复制后删除策略
- 僵尸文件检测由 portal 对比两个列表完成
