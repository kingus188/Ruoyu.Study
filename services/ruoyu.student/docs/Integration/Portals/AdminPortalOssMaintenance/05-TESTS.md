# AdminPortalOssMaintenance — 测试说明

## 重点测试场景

- 查看 OSS 对象列表
- 删除 OSS 对象
- 移动 OSS 对象
- uploads bucket 保护（拒绝删除）
- 僵尸文件检测

## 建议测试层级

- 集成测试：验证 portal 到 student 的完整链路

## 关键断言

- uploads bucket 对象删除被拒绝
- 移动操作先复制后删除
