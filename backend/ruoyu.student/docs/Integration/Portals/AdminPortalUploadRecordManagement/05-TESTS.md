# AdminPortalUploadRecordManagement — 测试说明

## 重点测试场景

- 查询所有学生的上传记录
- 删除上传记录（含/不含 OSS 文件删除）
- 手动触发 VL 分析
- 列出 OSS 对象和已注册路径
- 删除 OSS 对象（非 uploads bucket）
- 尝试删除 uploads bucket 对象被拒绝
- 移动 OSS 对象

## 建议测试层级

- 单元测试：验证 OSS 操作的权限控制
- 集成测试：验证 gRPC 入参到服务的映射
- 回归测试：验证 OSS 操作不影响业务数据

## 关键断言

- uploads bucket 删除被拒绝
- VL 分析不创建错题条目
- OSS 移动后源路径被删除
- 指纹数据与 OSS 删除同步
