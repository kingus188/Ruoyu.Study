# UserPortalImageUpload — 任务拆解

## 开发任务

- [ ] 确认 `user_portal` 先写 staging OSS 再调 student
- [ ] 核对 student 上传接口的入参与 portal 调用保持一致
- [ ] 核对 student 成功后是否返回稳定记录 ID
- [ ] 核对 portal 是否把 student 失败正确反馈给前端
- [ ] 核对 portal 未自行维护上传记录真相

## 文档任务

- [ ] 保持本功能点与 `SystemContext.md` 的 portal 定位一致
- [ ] 保持本功能点与 `Integration.md` 的边界描述一致

## 验证任务

- [ ] 验证成功上传后记录创建
- [ ] 验证重复图片被 student 拒绝
- [ ] 验证 student 失败时前端收到失败结果
