# modules — 内部业务能力文档

本目录存放 `ruoyu.student` 所有非集成功能的文档。

## 组织方式

- 第一层：业务域
- 第二层：功能点
- 每个功能点固定使用 6 件套：
  - `01-FEATURE.md`
  - `02-SPEC.md`
  - `03-DESIGN.md`
  - `04-TASKS.md`
  - `05-TESTS.md`
  - `06-CONVENTIONS.md`

## 当前功能域

| 功能域 | 说明 | 功能点 |
|--------|------|--------|
| [StudentProfile/](./StudentProfile/) | 学生档案管理 | StudentCreate, StudentQuery, StudentUpdate, LevelCalculation |
| [StudentUserMapping/](./StudentUserMapping/) | 学生与 Identity 账户映射 | UserStudentLink |
| [StudentOpenSubject/](./StudentOpenSubject/) | 学生开放学科 | AvailableSubjectList, OpenSubjectQuery, OpenSubjectSet |
| [ImageUpload/](./ImageUpload/) | 图片上传记录与指纹 | ImageUploadSubmit, UploadRecordRevision, ImageRotation, ImageFingerprint, FingerprintCleanup |
| [OssManagement/](./OssManagement/) | OSS 对象管理 | OssObjectList, OssObjectMove, OssObjectDelete, OssPathQuery |
| [VlImageAnalysis/](./VlImageAnalysis/) | VL 图片分析 | VlAnalyzer, UploadAnalysisWorker, ManualAnalyze, MistakeIntegration |

## 与其他目录的关系

- 外部系统交互文档 → [Integration/](../Integration/README.md)
- 数据库统一事实源 → [database/](../database/README.md)
- 服务级总览 → [overview/](../overview/README.md)

## 数据库依赖说明

模块文档中的数据库内容只保留"本功能依赖哪些表/字段/索引"的说明，完整表结构以 [database/](../database/README.md) 为唯一事实源。
