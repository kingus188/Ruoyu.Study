# 功能索引

> **共享库文档引用**
>
> 以下端点的端点清单、DTO、设计、UT 策略由共享库提供，单一事实源位于 [common BFF 共享库文档](../../../ruoyu.common/docs/bff-shared/README.md)：
> - 图片上传 `POST /api/image/upload-part` / `POST /api/image/upload` / `POST /api/image/check-images` → [MistakeUploadBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)
> - 图片代理 `GET /api/image` → [MistakeUploadBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)（含 GetImage 端点）
> - 上传记录管理 `/api/upload-record/*` / `/api/pending/*` → [MistakeUploadBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)
> - 设置默认学生 `POST /api/student/set-default` → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 枚举选项 `GET /api/enum-options` → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - SendSmsCode / 两种登录入口内的 Identity 调用、学生列表拉取 → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)

| 业务域 | 功能点入口 | 说明 |
|--------|------------|------|
| Auth | [学生端认证](./Auth/Login.md), [TeacherCheck](./Auth/TeacherCheck/01-FEATURE.md) | user_portal 独有业务（密码/短信认证后的学生关联 + 反查教师 SSO 跳转） |
| Image | [ImageUpload](./Image/ImageUpload.md) | user_portal 视角设计取舍（client_hashes 透传），端点在共享库 |
| Mistake | [MistakeManagement](./Mistake/MistakeManagement.md) | user_portal 独有业务（学生端错题 list/get/delete） |
| UploadRecord | [UploadRecordManagement](./UploadRecord/UploadRecordManagement.md) | user_portal 视角验收标准，端点在共享库 |
| Homework | [ViewAndSubmit](./Homework/ViewAndSubmit/01-FEATURE.md), [一次性作业提交](./Homework/NormalHomeworkSubmission.md), [每日打卡提交](./Homework/DailyCheckInSubmission.md) | 学生查看教师布置的作业 + 提交作业 / 每日打卡签到；替换旧 homework 分类（已删除）|
| Vocabulary | [词汇计划管理](./Vocabulary/Plans.md)、[每日学习](./Vocabulary/DailyLearning.md)、[无计划复习](./Vocabulary/FreeReview.md)、[统计与作业进度](./Vocabulary/Statistics.md)、[打卡日历](./Vocabulary/CheckIns.md) | 学生选书、计划创建/修改/结束与权限边界 |
| AI Tutor | [Conversation](./AiTutor/Conversation.md), [JSON and chat adapter](./AiTutor/JsonAdapter.md) | Detailed first streamed answers with transient text/photo history; optional recognize/solve routes |
| TextbookAudio | [Textbook audio](./TextbookAudio.md) | Authenticated Doctheca catalog and playback links, anonymous capability byte relay; 听课文 daily-module player; no vocabulary plan required |
