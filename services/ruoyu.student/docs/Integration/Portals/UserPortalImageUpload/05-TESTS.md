# UserPortalImageUpload — 测试说明

## 重点测试场景

- 正常上传图片并创建记录（建议不超过 9 张，为 VL 分析能力边界）
- staging 路径无效时 student 返回失败
- 重复图片被 student 去重拒绝
- student 成功后 staging 被清理或迁移
- student 失败时 portal 不返回伪成功

## 建议测试层级

- 接口测试：验证 portal 到 student 的 gRPC 调用
- 集成测试：验证 staging 到最终路径的处理
- 回归测试：验证上传成功后分析链路被触发

## 关键断言

- 返回稳定上传记录 ID
- portal 不持久化上传真相
- 上传状态以 student 返回结果为准
