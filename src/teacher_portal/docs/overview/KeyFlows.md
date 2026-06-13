# 关键流程 (KeyFlows)

## 流程 1：教师 SMS 登录

触发条件：教师在登录页输入手机号和验证码
参与服务：Teacher Portal → Identity Service, Student Service

```
Teacher Frontend     Teacher Portal        Identity Service    Student Service
     |                     |                      |                  |
     | POST /api/auth/     |                      |                  |
     |   sms-login         |                      |                  |
     |-------------------->|                      |                  |
     |                     | IsTeacherByPhone?    |                  |
     |                     |----(local DB)        |                  |
     |                     |                      |                  |
     |                     | GetToken(sms)        |                  |
     |                     |--------------------->|                  |
     |                     |  token + userInfo    |                  |
     |                     |<---------------------|                  |
     |                     |                      |                  |
     |                     | UpdateUserId(phone,  |                  |
     |                     |   userId) --(local)  |                  |
     |                     |                      |                  |
     |                     | GetStudentsByAccountId|                 |
     |                     |---------------------------------------->|
     |                     |  student list        |                  |
     |                     |<----------------------------------------|
     |                     |                      |                  |
     |  login response     |                      |                  |
     |  (token + students) |                      |                  |
     |<--------------------|                      |                  |
```

关键点：
- 如果手机号不在 teacher_accounts 表中，直接返回"无教师权限"
- 如果 Identity 返回的角色中没有 teacher，返回"教师权限验证失败"
- Student Service 查询失败时降级处理，不阻塞登录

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

## 流程 3：教师驳回错题

触发条件：教师驳回一条错题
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
- 驳回后删除错题条目
- 检查该上传记录下是否还有剩余条目
- 如果没有剩余条目，标记上传记录为已退回，通知学生重新提交
