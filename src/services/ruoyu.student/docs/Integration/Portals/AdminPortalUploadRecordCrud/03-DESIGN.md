# AdminPortalUploadRecordCrud — 设计说明

## 交互双方

- 调用方：`admin_portal`（OssUploadRecordController）
- 被调用方：`ruoyu.student`（StudentLearningGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `ruoyu.student` 只处理上传记录域数据，不处理管理员权限

## 数据流

1. 管理员查看上传记录列表
2. 管理员删除记录或重置状态
3. 管理员执行审核后清理

## 错误处理

- 参数校验失败：返回 `InvalidArgument`
- 记录不存在：返回 `NotFound`

## 边界决策

- student 不验证管理员权限
- 删除记录时级联清理指纹和 OSS 文件
