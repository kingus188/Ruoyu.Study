# Integration

本目录用于描述 `ruoyu.student` 与外部系统交互的功能块和功能点。

组织方式：

- 第一层：功能块
- 第二层：功能点
- 每个功能点固定使用 6 份文档：
  - `01-FEATURE.md`
  - `02-SPEC.md`
  - `03-DESIGN.md`
  - `04-TASKS.md`
  - `05-TESTS.md`
  - `06-CONVENTIONS.md`

当前已落的功能点：

**Identity**（`逻辑依赖：student 不主动调用 Identity API`）

- [IdentityContextResolution](./Identity/IdentityContextResolution/01-FEATURE.md)
- [IdentityAccountBinding](./Identity/IdentityAccountBinding/01-FEATURE.md)

**Mistake**（`student <-> mistake`）

- [SubmitMistakeUpload](./Mistake/SubmitMistakeUpload/01-FEATURE.md)
- [RemoveImagesFromRecord](./Mistake/RemoveImagesFromRecord/01-FEATURE.md)

**Homework**（`student -> homework`）

- [DispatchToHomework](./Homework/DispatchToHomework/01-FEATURE.md)

**Portals**（`portal -> student`）

- [UserPortalImageUpload](./Portals/UserPortalImageUpload/01-FEATURE.md)
- [UserPortalStudentContext](./Portals/UserPortalStudentContext/01-FEATURE.md)
- [TeacherPortalStudentContext](./Portals/TeacherPortalStudentContext/01-FEATURE.md)
- [AdminPortalStudentCrud](./Portals/AdminPortalStudentCrud/01-FEATURE.md)
- [AdminPortalAccountBinding](./Portals/AdminPortalAccountBinding/01-FEATURE.md)
- [AdminPortalOpenSubjectConfig](./Portals/AdminPortalOpenSubjectConfig/01-FEATURE.md)
- [AdminPortalUploadRecordCrud](./Portals/AdminPortalUploadRecordCrud/01-FEATURE.md)
- [AdminPortalManualAnalyze](./Portals/AdminPortalManualAnalyze/01-FEATURE.md)
- [AdminPortalOssMaintenance](./Portals/AdminPortalOssMaintenance/01-FEATURE.md)
- [TeacherPortalUploadAccess](./Portals/TeacherPortalUploadAccess/01-FEATURE.md)

**Oss**（`student -> OSS`）

- [OssImageStorage](./Oss/OssImageStorage/01-FEATURE.md)

**VlProvider**（`student -> VL Provider`）

- [VlImageAnalysis](./VlProvider/VlImageAnalysis/01-FEATURE.md)

使用原则：

- 顶层 [SystemContext.md](../overview/SystemContext.md) 负责全局视角
- 顶层 [Integration.md](../overview/Integration.md) 负责集成总表
- 本目录负责把每个外部交互点单独落细，做到可实现、可测试、可维护
