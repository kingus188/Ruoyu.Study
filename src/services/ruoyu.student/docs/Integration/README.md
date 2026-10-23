# 集成索引

| 外部系统 | 交互点入口 |
|----------|------------|
| Lexarbor / 学生词汇复习 | [DailyLearning](../modules/VocabularyLearning/DailyLearning.md)、[FreeReview](../modules/VocabularyLearning/FreeReview.md)（内部匿名词库调用，Portal身份注入边界） |
| Doctheca / 教材录音 | [TextbookAudio](../modules/TextbookAudio.md)（内部匿名只读 API 与限时代理字节转发，ADR-0021） |
| Homework | [DispatchToHomework](./Homework/DispatchToHomework/01-FEATURE.md) |
| Identity | [IdentityAccountBinding](./Identity/IdentityAccountBinding/01-FEATURE.md), [IdentityContextResolution](./Identity/IdentityContextResolution/01-FEATURE.md) |
| Mistake | [历史退回回执](./Mistake/ReturnedReceipt.md), [来源快照](./Mistake/SourceSnapshot.md), [服务身份](./Mistake/ServiceIdentity.md), [DeleteUploadRecordAfterReview](./Mistake/DeleteUploadRecordAfterReview/01-FEATURE.md), [MarkUploadRecordAsReturned](./Mistake/MarkUploadRecordAsReturned/01-FEATURE.md), [RemoveImagesFromRecord](./Mistake/RemoveImagesFromRecord/01-FEATURE.md), [SubmitMistakeUpload](./Mistake/SubmitMistakeUpload/01-FEATURE.md) |
| Oss | [OssImageStorage](./Oss/OssImageStorage/01-FEATURE.md) |
| Portals | [AdminPortalAccountBinding](./Portals/AdminPortalAccountBinding/01-FEATURE.md), [AdminPortalManualAnalyze](./Portals/AdminPortalManualAnalyze/01-FEATURE.md), [AdminPortalOpenSubjectConfig](./Portals/AdminPortalOpenSubjectConfig/01-FEATURE.md), [AdminPortalOssMaintenance](./Portals/AdminPortalOssMaintenance/01-FEATURE.md), [AdminPortalStudentCrud](./Portals/AdminPortalStudentCrud/01-FEATURE.md), [AdminPortalUploadRecordCrud](./Portals/AdminPortalUploadRecordCrud/01-FEATURE.md), [TeacherPortalStudentContext](./Portals/TeacherPortalStudentContext/01-FEATURE.md), [TeacherPortalUploadAccess](./Portals/TeacherPortalUploadAccess/01-FEATURE.md), [UserPortalImageUpload](./Portals/UserPortalImageUpload/01-FEATURE.md), [UserPortalStudentContext](./Portals/UserPortalStudentContext/01-FEATURE.md) |

[StorageReferences v1](../../../../../docs/integrations/StorageReferences.md)包含本域引用全集、shared snapshot schema/迁移、配置与验证门禁。
