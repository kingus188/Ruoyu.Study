# 共享常量定义

系统中的枚举值统一以 `int` 类型存储，通过常量类定义取值范围和显示名称映射。

源码位置：`src/services/ruoyu.common/src/Ruoyu.Study.Common/Constants/`

## SubjectConstants — 学科

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 语文 | CHINESE |
| 2 | 数学 | MATHEMATICS |
| 3 | 英语 | ENGLISH |
| 4 | 物理 | PHYSICS |
| 5 | 化学 | CHEMISTRY |
| 6 | 生物 | BIOLOGY |
| 7 | 历史 | HISTORY |
| 8 | 地理 | GEOGRAPHY |
| 9 | 政治 | POLITICS |

取值范围：1 ~ 9

源码：`Constants/SubjectConstants.cs`

## GradeConstants — 年级

| 值 | 简称 | 全称 | 英文名 |
|----|------|------|--------|
| 1 | 一年级 | 小学一年级 | GRADE_PRIMARY_1 |
| 2 | 二年级 | 小学二年级 | GRADE_PRIMARY_2 |
| 3 | 三年级 | 小学三年级 | GRADE_PRIMARY_3 |
| 4 | 四年级 | 小学四年级 | GRADE_PRIMARY_4 |
| 5 | 五年级 | 小学五年级 | GRADE_PRIMARY_5 |
| 6 | 六年级 | 小学六年级 | GRADE_PRIMARY_6 |
| 7 | 初一 | 初中一年级 | GRADE_MIDDLE_1 |
| 8 | 初二 | 初中二年级 | GRADE_MIDDLE_2 |
| 9 | 初三 | 初中三年级 | GRADE_MIDDLE_3 |
| 10 | 高一 | 高中一年级 | GRADE_HIGH_1 |
| 11 | 高二 | 高中二年级 | GRADE_HIGH_2 |
| 12 | 高三 | 高中三年级 | GRADE_HIGH_3 |

取值范围：1 ~ 12

源码：`Constants/GradeConstants.cs`

## ClassificationConstants — 分类

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 错题 | MISTAKE |
| 2 | 作业 | HOMEWORK |

源码：`Constants/ClassificationConstants.cs`

## UploadStatusConstants — 上传状态

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 待处理 | PENDING |
| 2 | 处理中 | PROCESSING |
| 3 | 审核中 | UNDER_REVIEW |
| 4 | 处理失败 | FAILED |
| 5 | 已退回 | RETURNED |

源码：`Constants/UploadStatusConstants.cs`

## ReviewStatusConstants — 审核状态

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 待审核 | PENDING_REVIEW |
| 2 | 已确认 | CONFIRMED |
| 3 | 已退回 | REJECTED |

源码：`Constants/ReviewStatusConstants.cs`

## OssPathPrefixConstants — OSS 路径前缀

OSS 对象存储的路径命名空间前缀，是系统内部约定（不随环境变化），故硬编码为常量而非配置项。

| 常量 | 值 | 用途 |
|------|----|------|
| `Uploads` | `uploads/` | 上传中的图片（学生上传后、审核迁移前） |
| `Mistakes` | `mistakes/` | 已审核错题图片（教师确认后从 `uploads/` 迁移而来） |
| `Homework` | `homework/` | 作业图片（预留，homework 服务当前未接入 OSS） |
| `All` | `["uploads/", "mistakes/", "homework/"]` | 所有已知前缀的只读列表，按对象生命周期顺序排列 |

### 使用场景

- **图片指纹懒验证**（student 服务）：指纹记录的 `oss_path` 在 OSS 中不存在时，遍历 `All` 列表，用相同后缀替换前缀后 HEAD 检查。例如 `uploads/student-1/img.jpg` → `mistakes/student-1/img.jpg`，命中则更新指纹路径并视为真重复。
- **孤儿指纹对账**（student 服务 `FingerprintCleanupWorker`）：扫描 `upload_record_id IS NULL` 的指纹，执行与懒验证相同的跨前缀查找逻辑。

### 设计约束

- **不可配置**：前缀是系统内部命名空间约定，不随环境变化。做成配置项会被运维误改导致去重失效（曾发生的坑：生产环境只配 `uploads/` 导致已审核错题的指纹被误删）。
- **新增前缀需走代码评审**：新增前缀意味着新的 OSS 命名空间，需同步更新文档和受影响服务的懒验证逻辑。
- **与 `OssBucket` 枚举的关系**：`OssBucket`（见 [shared-services.md](./shared-services.md)）是 S3 桶的逻辑枚举，包含 `Questions`/`Documents`/`Vocabulary` 等非图片桶；`OssPathPrefixConstants` 只包含图片相关的前缀（指纹懒验证只跨图片前缀查找）。

源码：`Constants/OssPathPrefixConstants.cs`

> **历史记录**：`ErrorTypeConstants`（错误类型：概念理解/计算错误/审题不清/思路错误/步骤遗漏/其他）于 2026 年 6 月下线。错题的错误类型因枚举无法覆盖全部情况已弃用，未来可能改为由教师/学生打自由 tag。如需保留错误分析信息，请使用错题原因（`rootCause`）字段。

## 测试覆盖

测试位置：`test/Ruoyu.Study.Common.Tests/`

| 测试文件 | 覆盖范围 |
|----------|----------|
| `SubjectConstantsTests.cs` | MinValue/MaxValue、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效）、FromDisplayName（null/有效/无效）、IsValid、DateFormat |
| `GradeConstantsTests.cs` | MinValue/MaxValue、DisplayNames/FullDisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetFullDisplayName（有效/无效）、GetEnglishName（有效/无效）、FromDisplayName（null/简称/全称/大小写/无效）、IsValid |
| `ClassificationConstantsTests.cs` | Mistake/Homework 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `UploadStatusConstantsTests.cs` | Pending/Processing/UnderReview/Failed/Returned 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `ReviewStatusConstantsTests.cs` | Pending/Confirmed/Rejected 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `OssPathPrefixConstantsTests.cs` | Uploads/Mistakes/Homework 常量值、`All` 列表计数与顺序、所有常量以 `/` 结尾、`All` 包含全部已知前缀 |

### 测试设计要点

- 每个常量类的 `GetDisplayName`/`GetEnglishName` 必须覆盖**有效值**和**无效值**（0、负数、超出 MaxValue）两类场景
- `FromDisplayName`（仅 Subject/Grade）需覆盖 null、有效简称、无效字符串三条分支
- `GradeConstants.FromDisplayName` 额外覆盖全称匹配（含大小写不敏感）分支，因其实现包含 `FullDisplayNames` 回退逻辑
