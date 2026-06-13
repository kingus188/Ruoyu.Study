# modules — 内部业务能力文档

本目录存放 `ruoyu.student` 所有非集成功能的文档。每个功能点围绕一个核心用户故事展开。

## 组织方式

```
modules/
└── {业务域}/          # 第一层：按业务领域分组
    └── {功能点}/      # 第二层：一个功能点 = 一个核心用户故事
        ├── 01-FEATURE.md      # 功能概述、用户故事、验收条件、范围外
        ├── 02-SPEC.md         # 详细需求、可验证验收标准、NFR、测试策略
        ├── 03-DESIGN.md       # 文件结构、接口签名、数据依赖
        ├── 04-TASKS.md        # 任务清单（JSON 格式，含状态和依赖）
        ├── 05-TESTS.md        # 测试计划（Given-When-Then）
        └── 06-CONVENTIONS.md  # 命名约定、日志规范、错误消息模板
```

### 6 件套各文件职责

| 文件 | 回答什么问题 | 何时查阅 |
|------|-------------|----------|
| 01-FEATURE | 这个功能做什么、不做什么？ | 快速了解功能范围 |
| 02-SPEC | 具体需求是什么、怎么验收？ | 写代码前确认需求 |
| 03-DESIGN | 代码在哪里、接口怎么调、数据怎么流？ | 定位代码、理解实现 |
| 04-TASKS | 有哪些待做/待修/待评审的任务？ | 规划开发工作 |
| 05-TESTS | 已有测试覆盖了什么、还缺什么？ | 补测试、验证功能 |
| 06-CONVENTIONS | 命名/日志/错误消息遵循什么规范？ | 编码时保持一致 |

## 当前功能域

| 功能域 | 说明 | 功能点 |
|--------|------|--------|
| [StudentProfile/](./StudentProfile/) | 学生档案管理 | StudentCreate, StudentQuery, StudentUpdate, LevelCalculation [待实现] |
| [StudentUserMapping/](./StudentUserMapping/) | 学生与 Identity 账户映射 | UserStudentLink |
| [StudentOpenSubject/](./StudentOpenSubject/) | 学生开放学科 | AvailableSubjectList, OpenSubjectQuery, OpenSubjectSet |
| [ImageUpload/](./ImageUpload/) | 图片上传记录与指纹 | ImageUploadSubmit, UploadRecordRevision, ImageRotation, ImageFingerprint, FingerprintCleanup |
| [OssManagement/](./OssManagement/) | OSS 对象管理 | OssObjectList, OssObjectMove, OssObjectDelete, OssPathQuery |
| [VlImageAnalysis/](./VlImageAnalysis/) | VL 图片分析 | VlAnalyzer, UploadAnalysisWorker, ManualAnalyze, MistakeIntegration |

## 与其他目录的关系

- 外部系统交互文档 → [Integration/](../Integration/README.md)
- 数据库统一事实源 → [database/](../database/README.md)
- 服务级总览 → [overview/](../overview/README.md)
- 开发执行支持 → [development/](../development/README.md)

## 数据库依赖说明

模块文档中的数据库内容只保留"本功能依赖哪些表/字段/索引"的说明，完整表结构以 [database/](../database/README.md) 为唯一事实源。若两者冲突，以 database/ 为准。
