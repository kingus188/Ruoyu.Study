# 集成索引

> **Mistake 消费方（[ADR-0031](../../../../../docs/adr/0031-retire-mistake-to-emenda.md)）**：Mistake 服务已迁出为外部仓库 [Emenda](https://github.com/philfanzhou/Emenda)；下表 Mistake 行描述的交互由 Emenda 承接（轮询采集继续，wire 合同与 ADR-0014 服务身份不变；审核退回不再创建退回记录）。历史文档保持原文。

| 外部系统 | 交互点入口 |
|----------|------------|
| Lexarbor / 学生词汇复习 | [DailyLearning](../modules/VocabularyLearning/DailyLearning.md)、[FreeReview](../modules/VocabularyLearning/FreeReview.md)（内部匿名词库调用，Portal身份注入边界） |
| Doctheca / 教材录音 | [TextbookAudio](../modules/TextbookAudio.md)（内部匿名只读 API 与限时代理字节转发，ADR-0021） |
| Homework | [DispatchToHomework](./Homework/DispatchToHomework/01-FEATURE.md) |
| Identity | [IdentityAccountBinding](./Identity/IdentityAccountBinding/01-FEATURE.md), [IdentityContextResolution](./Identity/IdentityContextResolution/01-FEATURE.md) |
| Mistake | [历史退回回执](./Mistake/ReturnedReceipt.md), [来源快照](./Mistake/SourceSnapshot.md), [服务身份](./Mistake/ServiceIdentity.md), [DeleteUploadRecordAfterReview](./Mistake/DeleteUploadRecordAfterReview/01-FEATURE.md), [MarkUploadRecordAsReturned](./Mistake/MarkUploadRecordAsReturned/01-FEATURE.md), [RemoveImagesFromRecord](./Mistake/RemoveImagesFromRecord/01-FEATURE.md), [SubmitMistakeUpload](./Mistake/SubmitMistakeUpload/01-FEATURE.md) |
| Oss | [OssImageStorage](./Oss/OssImageStorage/01-FEATURE.md) |
| Portals | [TeacherPortalStudentContext](./Portals/TeacherPortalStudentContext/01-FEATURE.md), [TeacherPortalUploadAccess](./Portals/TeacherPortalUploadAccess/01-FEATURE.md), [UserPortalImageUpload](./Portals/UserPortalImageUpload/01-FEATURE.md), [UserPortalStudentContext](./Portals/UserPortalStudentContext/01-FEATURE.md) |
