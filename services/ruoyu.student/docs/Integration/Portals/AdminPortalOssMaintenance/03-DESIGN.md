# AdminPortalOssMaintenance — 设计说明

## 交互双方

- 调用方：`admin_portal`（OssController）
- 被调用方：`ruoyu.student`（StudentLearningGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `ruoyu.student` 通过 IOssService 与 OSS 交互，不直接依赖具体实现

## 数据流

1. 管理员查看 OSS 对象列表
2. 管理员删除或移动对象
3. 管理员查询已注册路径（僵尸文件检测）

## 错误处理

- 参数校验失败：返回 `InvalidArgument`
- uploads bucket 保护：返回错误
- OSS 操作失败：返回具体错误信息

## 边界决策

- student 不验证管理员权限
- uploads bucket 受保护，不允许直接删除
- 移动操作不更新 image_fingerprint 中的 oss_path
