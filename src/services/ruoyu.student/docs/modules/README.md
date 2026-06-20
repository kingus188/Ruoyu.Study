# 功能索引

| 业务域 | 功能点入口 |
|--------|------------|
| ImageUpload | [FingerprintCleanup](./ImageUpload/FingerprintCleanup/01-FEATURE.md), [ImageFingerprint](./ImageUpload/ImageFingerprint/01-FEATURE.md), [ImageRotation](./ImageUpload/ImageRotation/01-FEATURE.md), [ImageUploadSubmit](./ImageUpload/ImageUploadSubmit/01-FEATURE.md), [UploadRecordRevision](./ImageUpload/UploadRecordRevision/01-FEATURE.md) |
| OssManagement | [OssObjectDelete](./OssManagement/OssObjectDelete/01-FEATURE.md), [OssObjectList](./OssManagement/OssObjectList/01-FEATURE.md), [OssObjectMove](./OssManagement/OssObjectMove/01-FEATURE.md), [OssPathQuery](./OssManagement/OssPathQuery/01-FEATURE.md) |
| StudentOpenSubject | [AvailableSubjectList](./StudentOpenSubject/AvailableSubjectList/01-FEATURE.md), [OpenSubjectQuery](./StudentOpenSubject/OpenSubjectQuery/01-FEATURE.md), [OpenSubjectSet](./StudentOpenSubject/OpenSubjectSet/01-FEATURE.md) |
| StudentProfile | [StudentCreate](./StudentProfile/StudentCreate/01-FEATURE.md), [StudentQuery](./StudentProfile/StudentQuery/01-FEATURE.md), [StudentUpdate](./StudentProfile/StudentUpdate/01-FEATURE.md) |
| StudentUserMapping | [UserStudentLink](./StudentUserMapping/UserStudentLink/01-FEATURE.md) |
| VlImageAnalysis | [ManualAnalyze](./VlImageAnalysis/ManualAnalyze/01-FEATURE.md) — 手动触发分析(已迁移至 Mistake), ~~MistakeIntegration~~ (已移除), ~~UploadAnalysisWorker~~ (已替换为 ImageClassificationWorker), [VlAnalyzer](./VlImageAnalysis/VlAnalyzer/01-FEATURE.md) — 保留供手动触发 |
| ImageClassification | ImageClassificationWorker — 简单分类器，将所有图片标记为 "mistake"，设置状态为 Processing，等待 Mistake 轮询 |
