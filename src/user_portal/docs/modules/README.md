# 功能索引

> **共享库文档引用**
>
> 以下端点的端点清单、DTO、设计、UT 策略由共享库提供，单一事实源位于 [common BFF 共享库文档](../../../services/ruoyu.common/docs/bff-shared/README.md)：
> - 图片上传 `POST /api/image/upload-part` / `POST /api/image/upload` / `POST /api/image/check-images` → [MistakeUploadBff.Shared](../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md)
> - 图片代理 `GET /api/image` → [MistakeUploadBff.Shared](../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md)（含 GetImage 端点）
> - 上传记录管理 `/api/upload-record/*` / `/api/pending/*` → [MistakeUploadBff.Shared](../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md)
> - 设置默认学生 `POST /api/student/set-default` → [PortalAuthBff.Shared](../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 枚举选项 `GET /api/enum-options` → [PortalAuthBff.Shared](../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - SendSmsCode / SmsLogin 内的 Identity 调用、学生列表拉取 → [PortalAuthBff.Shared](../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)

| 业务域 | 功能点入口 | 说明 |
|--------|------------|------|
| Auth | [SmsLogin](./Auth/SmsLogin/01-FEATURE.md), [TeacherCheck](./Auth/TeacherCheck/01-FEATURE.md) | user_portal 独有业务（学生 SmsLogin 角色 + 反查教师 SSO 跳转） |
| Image | [ImageUpload](./Image/ImageUpload/01-FEATURE.md) | user_portal 视角设计取舍（client_hashes 透传），端点在共享库 |
| Mistake | [MistakeManagement](./Mistake/MistakeManagement/01-FEATURE.md) | user_portal 独有业务（学生端错题 list/get/delete） |
| UploadRecord | [UploadRecordManagement](./UploadRecord/UploadRecordManagement/01-FEATURE.md) | user_portal 视角验收标准，端点在共享库 |
| Homework | [ViewAndSubmit](./Homework/ViewAndSubmit/01-FEATURE.md) | 学生查看教师布置的作业 + 提交作业 / 每日打卡签到；替换旧 homework 分类（已删除）|
