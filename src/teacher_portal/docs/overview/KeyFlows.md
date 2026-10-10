# 关键流程 (KeyFlows)

## 流程 1：教师登录

教师提交账号密码或手机号验证码，Portal 调用 SignaCore 对应 password/sms grant。两种方式进入同一个认证后处理：校验成功必要字段 → 认证 userId 的本地教师身份（仅短信保留已验证手机号兼容）→ teacher 角色 → 短信资料回填 → userId 科目与学生查询 → 现有登录响应。

拒绝不返回令牌、不查学生、不回填资料。密码登录的展示手机号取本地记录，已有映射与科目不变；学生服务故障保留原空列表降级，无科目保持可登录。详细输入、输出、错误语义和验证见 [教师登录](../modules/Auth/Login.md)，共享 SSO、回调和 /me 行为沿用原契约。

## 流程 2：教师审核错题（确认）

触发条件：教师确认一条错题
参与服务：Teacher Portal → Mistake Service, Student Service

```
Teacher Frontend     Teacher Portal        Mistake Service     Student Service
     |                     |                      |                  |
     | POST /api/mistake/  |                      |                  |
     |   review-item       |                      |                  |
     |  (status=2 confirm) |                      |                  |
     |-------------------->|                      |                  |
     |                     | ReviewMistakeItem    |                  |
     |                     |--------------------->|                  |
     |                     |  success +           |                  |
     |                     |  removedImagePaths   |                  |
     |                     |<---------------------|                  |
     |                     |                      |                  |
     |                     | RemoveImagesFromRecord|                 |
     |                     |---------------------------------------->|
     |                     |                      |                  |
     |                     | DeleteUploadRecordAfterReview           |
     |                     |---------------------------------------->|
     |                     |                      |                  |
     |  { success: true }  |                      |                  |
     |<--------------------|                      |                  |
```

关键点：
- 确认审核后，Mistake Service 返回 RemovedImagePaths
- Teacher Portal 调用 Student Service 移除已处理图片并删除上传记录
- Student Service 调用失败仅记录 Warning，不阻塞主流程

## 流程 3：教师退回错题

触发条件：教师退回一条错题
参与服务：Teacher Portal → Mistake Service, Student Service

```
Teacher Frontend     Teacher Portal        Mistake Service     Student Service
     |                     |                      |                  |
     | POST /api/mistake/  |                      |                  |
     |   review-item       |                      |                  |
     |  (status=3 reject)  |                      |                  |
     |-------------------->|                      |                  |
     |                     | ReviewMistakeItem    |                  |
     |                     |--------------------->|                  |
     |                     |  success             |                  |
     |                     |<---------------------|                  |
     |                     |                      |                  |
     |                     | DeleteMistakeItem    |                  |
     |                     |--------------------->|                  |
     |                     |  success             |                  |
     |                     |<---------------------|                  |
     |                     |                      |                  |
     |                     | GetMistakeItemsByUpload                 |
     |                     |--------------------->|                  |
     |                     |  remaining items     |                  |
     |                     |<---------------------|                  |
     |                     |                      |                  |
     |                     | [if no remaining]    |                  |
     |                     | MarkUploadRecordAsReturned              |
     |                     |---------------------------------------->|
     |                     |                      |                  |
     |  { success: true }  |                      |                  |
     |<--------------------|                      |                  |
```

关键点：
- 退回后删除错题条目
- 检查该上传记录下是否还有剩余条目
- 如果没有剩余条目，标记上传记录为已退回，通知学生重新提交
