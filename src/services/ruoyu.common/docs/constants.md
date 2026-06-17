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
| 3 | 已驳回 | REJECTED |

源码：`Constants/ReviewStatusConstants.cs`

## ErrorTypeConstants — 错误类型

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 概念理解 | CONCEPT |
| 2 | 计算错误 | CALCULATION |
| 3 | 审题不清 | MISREAD |
| 4 | 思路错误 | METHOD |
| 5 | 步骤遗漏 | OMISSION |
| 6 | 其他 | OTHER |

取值范围：1 ~ 6

源码：`Constants/ErrorTypeConstants.cs`

## 测试覆盖

测试位置：`test/Ruoyu.Study.Common.Tests/`

| 测试文件 | 覆盖范围 |
|----------|----------|
| `SubjectConstantsTests.cs` | MinValue/MaxValue、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效）、FromDisplayName（null/有效/无效）、IsValid、DateFormat |
| `GradeConstantsTests.cs` | MinValue/MaxValue、DisplayNames/FullDisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetFullDisplayName（有效/无效）、GetEnglishName（有效/无效）、FromDisplayName（null/简称/全称/大小写/无效）、IsValid |
| `ClassificationConstantsTests.cs` | Mistake/Homework 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `UploadStatusConstantsTests.cs` | Pending/Processing/UnderReview/Failed/Returned 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `ReviewStatusConstantsTests.cs` | Pending/Confirmed/Rejected 常量、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效）、GetEnglishName（有效/无效） |
| `ErrorTypeConstantsTests.cs` | MinValue/MaxValue、DisplayNames/EnglishNames 计数、GetDisplayName（有效/无效，注意无效返回"其他"而非"未知"）、GetEnglishName（有效/无效，注意无效返回"OTHER"而非"UNKNOWN"）、IsValid |

### 测试设计要点

- 每个常量类的 `GetDisplayName`/`GetEnglishName` 必须覆盖**有效值**和**无效值**（0、负数、超出 MaxValue）两类场景
- `FromDisplayName`（仅 Subject/Grade）需覆盖 null、有效简称、无效字符串三条分支
- `GradeConstants.FromDisplayName` 额外覆盖全称匹配（含大小写不敏感）分支，因其实现包含 `FullDisplayNames` 回退逻辑
- `ErrorTypeConstants` 的无效值返回值与其它常量类不同（"其他"/"OTHER" 而非 "未知"/"UNKNOWN"），测试需显式断言此差异
