# Integration — 外部系统交互文档

本目录存放 `ruoyu.student` 与外部系统交互的功能块和功能点文档。

## 组织方式

```
Integration/
└── {外部系统}/        # 第一层：按外部系统分组
    └── {交互点}/      # 第二层：一个交互点 = 一个核心用户故事
        ├── 01-FEATURE.md      # 交互概述、用户故事、验收条件、范围外
        ├── 02-SPEC.md         # 详细需求、可验证验收标准、NFR、测试策略
        ├── 03-DESIGN.md       # 文件结构、接口签名、数据依赖
        ├── 04-TASKS.md        # 任务清单（JSON 格式，含状态和依赖）
        ├── 05-TESTS.md        # 测试计划（Given-When-Then）
        └── 06-CONVENTIONS.md  # 命名约定、日志规范、错误消息模板
```

### 6 件套各文件职责

| 文件 | 回答什么问题 | 何时查阅 |
|------|-------------|----------|
| 01-FEATURE | 这个交互做什么、不做什么？ | 快速了解交互范围 |
| 02-SPEC | 具体需求是什么、怎么验收？ | 联调前确认协议 |
| 03-DESIGN | 代码在哪里、接口怎么调、数据怎么流？ | 定位代码、理解实现 |
| 04-TASKS | 有哪些待做/待修/待评审的任务？ | 规划开发工作 |
| 05-TESTS | 已有测试覆盖了什么、还缺什么？ | 补测试、验证交互 |
| 06-CONVENTIONS | 命名/日志/错误消息遵循什么规范？ | 编码时保持一致 |

## 当前外部系统交互

**Identity**（逻辑依赖：student 不主动调用 Identity API）

- [IdentityContextResolution](./Identity/IdentityContextResolution/01-FEATURE.md) — 通过 identity_account_id 解析学生上下文
- [IdentityAccountBinding](./Identity/IdentityAccountBinding/01-FEATURE.md) — 绑定/解绑 Identity 账户与学生

**Mistake**（student ↔ mistake）

- [SubmitMistakeUpload](./Mistake/SubmitMistakeUpload/01-FEATURE.md) — 向 mistake 服务提交错题上传
- [RemoveImagesFromRecord](./Mistake/RemoveImagesFromRecord/01-FEATURE.md) — mistake 审核后移除图片
- [MarkUploadRecordAsReturned](./Mistake/MarkUploadRecordAsReturned/01-FEATURE.md) — mistake 审核退回后标记记录状态
- [DeleteUploadRecordAfterReview](./Mistake/DeleteUploadRecordAfterReview/01-FEATURE.md) — mistake 审核完成后删除空记录

**Homework**（student → homework）

- [DispatchToHomework](./Homework/DispatchToHomework/01-FEATURE.md) — 向 homework 服务分发作业

**Portals**（portal → student）

- [UserPortalImageUpload](./Portals/UserPortalImageUpload/01-FEATURE.md) — 用户端上传图片
- [UserPortalStudentContext](./Portals/UserPortalStudentContext/01-FEATURE.md) — 用户端解析学生上下文
- [TeacherPortalStudentContext](./Portals/TeacherPortalStudentContext/01-FEATURE.md) — 教师端解析学生上下文
- [AdminPortalStudentCrud](./Portals/AdminPortalStudentCrud/01-FEATURE.md) — 管理端学生 CRUD
- [AdminPortalAccountBinding](./Portals/AdminPortalAccountBinding/01-FEATURE.md) — 管理端账户绑定
- [AdminPortalOpenSubjectConfig](./Portals/AdminPortalOpenSubjectConfig/01-FEATURE.md) — 管理端开放学科配置
- [AdminPortalUploadRecordCrud](./Portals/AdminPortalUploadRecordCrud/01-FEATURE.md) — 管理端上传记录管理
- [AdminPortalManualAnalyze](./Portals/AdminPortalManualAnalyze/01-FEATURE.md) — 管理端手动分析
- [AdminPortalOssMaintenance](./Portals/AdminPortalOssMaintenance/01-FEATURE.md) — 管理端 OSS 维护
- [TeacherPortalUploadAccess](./Portals/TeacherPortalUploadAccess/01-FEATURE.md) — 教师端上传记录访问

**Oss**（student → OSS）

- [OssImageStorage](./Oss/OssImageStorage/01-FEATURE.md) — OSS 图片存储抽象

**VlProvider**（student → VL Provider）

- [VlImageAnalysis](./VlProvider/VlImageAnalysis/01-FEATURE.md) — VL 图片分析集成

## 与其他目录的关系

- 服务级集成总表 → [overview/Integration.md](../overview/Integration.md)
- 服务级系统上下文 → [overview/SystemContext.md](../overview/SystemContext.md)
- 内部业务能力 → [modules/](../modules/README.md)
- 数据库事实源 → [database/](../database/README.md)
