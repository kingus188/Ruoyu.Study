# 功能索引

> **共享库文档引用**
>
> 图片上传（ImageUpload）和上传记录管理（UploadRecordManagement）的端点清单、DTO、设计由共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 提供，单一事实源位于 [common BFF 共享库文档](../../../services/ruoyu.common/docs/bff-shared/README.md)。本目录各模块文档仅保留 user_portal 视角的验收标准与适配说明。
>
> **Portal 特有逻辑**
>
> 图片查看（ImageServing，`GET /api/image` 代理）、错题管理（MistakeManagement，学生端 list/get/delete）、Auth、Student、EnumOptions 为 user_portal 本地逻辑，不涉及共享库。

| 业务域 | 功能点入口 |
|--------|------------|
| Auth | [SmsLogin](./Auth/SmsLogin/01-FEATURE.md), [TeacherCheck](./Auth/TeacherCheck/01-FEATURE.md) |
| EnumOptions | [EnumOptionsQuery](./EnumOptions/EnumOptionsQuery/01-FEATURE.md) |
| Image | [ImageServing](./Image/ImageServing/01-FEATURE.md), [ImageUpload](./Image/ImageUpload/01-FEATURE.md) |
| Mistake | [MistakeManagement](./Mistake/MistakeManagement/01-FEATURE.md) |
| Student | [DefaultStudent](./Student/DefaultStudent/01-FEATURE.md) |
| UploadRecord | [UploadRecordManagement](./UploadRecord/UploadRecordManagement/01-FEATURE.md) |
