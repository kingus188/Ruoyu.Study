# Homework — 测试计划 (TESTS)

测试工具：`xUnit` + `Moq` + `FluentAssertions`。

> 协议策略（ADR-003）：homework 为 WebAPI-Only（2026-07-12 实施）。本文件描述 HTTP 端点 + DomainService 的 UT/IT。gRPC 测试已随 `HomeworkServiceImpl` 删除而移除。

## 运行方式

```bash
cd src/services/ruoyu.homework/src
dotnet test Ruoyu.Study.Homework.sln --configuration Release

# 仅 PeriodCheckIn 测试
dotnet test --filter "FullyQualifiedName~PeriodicCheckIn"

# 仅 Normal HTTP 测试
dotnet test --filter "FullyQualifiedName~NormalHttp"
```

## 单元测试清单

### HomeworkDomainServiceTests（Normal 9 方法 + PeriodicCheckIn 5 方法 + 评分引擎）

#### CreateHomework

| 测试方法 | 覆盖 |
|---------|------|
| `CreateHomework_EmptyStudentId_ReturnsError` | FR-01, AC-01 |
| `CreateHomework_InvalidSubject_ReturnsError` | FR-01 |
| `CreateHomework_InvalidGrade_ReturnsError` | FR-01 |
| `CreateHomework_OnlyComments_Success` | FR-01 |
| `CreateHomework_OnlyImages_Success` | FR-01 |
| `CreateHomework_WithDeadline_Success` | FR-01 |
| `CreateHomework_DomainThrows_InvalidArgument` | FR-01 |
| `CreateHomeworkAsync_WithoutImagesAndComments_SucceedsForNormalType` | FR-01（Normal 类型不再要求 images/comments） |

#### GetHomework

| 测试方法 | 覆盖 |
|---------|------|
| `GetHomework_NotFound_ReturnsNull` | FR-03, AC-03 |
| `GetHomework_StudentIdMismatch_ReturnsNull` | FR-03 |
| `GetHomework_WithDetail_FullView` | FR-03 |
| `GetHomework_WithoutDetail_DetailNull` | FR-03 |

#### GetHomeworkList

| 测试方法 | 覆盖 |
|---------|------|
| `GetList_ReturnsPage` | FR-02 |
| `GetList_Empty_ReturnsEmpty` | FR-02 |
| `GetList_TotalPages_Ceil` | FR-02 |

#### UpdateHomework

| 测试方法 | 覆盖 |
|---------|------|
| `UpdateHomework_EmptyId_ReturnsError` | FR-04 |
| `UpdateHomework_DomainThrows_InvalidArgument` | FR-04 |
| `UpdateHomework_Success` | FR-04 |
| `UpdateHomework_NotFound_ReturnsFalse` | FR-04 |

#### DeleteHomework

| 测试方法 | 覆盖 |
|---------|------|
| `DeleteHomework_Success` | FR-05 |
| `DeleteHomework_NotFound_ReturnsFalse` | FR-05 |
| `DeleteHomework_InvalidGuid_ThrowsFormatException` | FR-05 |

#### SubmitHomework

| 测试方法 | 覆盖 |
|---------|------|
| `SubmitHomework_Success` | FR-06, AC-03 |
| `SubmitHomework_NotFound_ReturnsFalse` | FR-06 |
| `SubmitHomework_StudentIdMismatch_ReturnsFalse` | FR-06 |
| `SubmitHomework_EmptyImagesAndComments_ReturnsError` | FR-06 |
| `SubmitHomework_EmptyImageList_Success` | FR-06 |

#### ReviewHomework

| 测试方法 | 覆盖 |
|---------|------|
| `ReviewHomework_Success` | FR-07, AC-04 |
| `ReviewHomeworkAsync_WithPercentage_ShouldAcceptDecimalResult` | FR-07：正确率支持 0–100 和两位小数 |
| `ReviewHomeworkAsync_With150PointScheme_ShouldAcceptDecimalResult` | FR-07：分数制支持自定义满分和两位小数 |
| `ReviewHomeworkAsync_WithCommentOnly_ShouldNotRequireValue` | FR-07：仅评语不要求评分数值 |
| `ReviewHomeworkAsync_WhenAlreadyReviewed_ShouldUpdateResultAndLog` | FR-07, AC-04：允许再次批阅并记录变化 |
| `ReviewHomeworkAsync_ByDifferentTeacher_ShouldReview` | FR-07：任务创建教师不限制批阅，记录实际 reviewer |
| `SaveAnnotation_DifferentTeacher_IsAllowedAndRecordsActualEditor` | 任务创建教师不限制图片批注，记录实际 editor |
| `ReviewHomework_NotFound_ReturnsFalse` | FR-07 |

#### LogHomeworkProcess

| 测试方法 | 覆盖 |
|---------|------|
| `LogProcess_Success` | FR-08, AC-05 |
| `LogProcess_NotFound_ReturnsFalse` | FR-08 |

#### GetHomeworkProcessHistory

| 测试方法 | 覆盖 |
|---------|------|
| `GetHistory_ReturnsLogs` | FR-09 |
| `GetHistory_Empty_ReturnsEmpty` | FR-09 |

### PeriodicCheckInDomainServiceTests

#### CreatePeriodicTask

| 测试方法 | 覆盖 |
|---------|------|
| `CreatePeriodic_EmptyStudentIds_ReturnsError` | FR-10, AC-06 |
| `CreatePeriodic_InvalidPeriodDays_ReturnsError` | FR-10 |
| `CreatePeriodic_InvalidWindowDays_ReturnsError` | FR-10 |
| `CreatePeriodic_Success_ReturnsHomeworkIds` | FR-10 |

#### DailySubmit

| 测试方法 | 覆盖 |
|---------|------|
| `DailySubmit_FirstTime_Inserts` | FR-12, AC-07 |
| `DailySubmit_DuplicateDate_Updates_Idempotent` | FR-12, NFR-02 |
| `DailySubmit_NotPeriodicType_ReturnsError` | FR-12 |
| `DailySubmit_WrongStudent_ReturnsError` | FR-12 |
| `DailySubmit_Overdue_StatusLate_Penalty` | FR-12, AC-08 |

#### GetCalendar

| 测试方法 | 覆盖 |
|---------|------|
| `GetCalendar_ReturnsAllDays` | FR-11, AC-08 |
| `GetCalendar_CorrectStatusPerDay` | FR-11 |

#### GetStudentsProgress

| 测试方法 | 覆盖 |
|---------|------|
| `GetProgress_ReturnsAllStudents` | FR-14 |
| `GetProgress_CorrectCompletionRate` | FR-14 |

#### GetStudentCalendarForTeacher（教师查看单个学生打卡照片）

| 测试方法 | 覆盖 |
|---------|------|
| `GetStudentCalendarForTeacherAsync_ResolvesRequestedStudentRowInBatch` | 批次内按 studentId 定位该生自己那行，返回其 imagePaths；不读代表行 |
| `GetStudentCalendarForTeacherAsync_UppercaseStoredGuid_ResolvesStudentRow` | 存储大小写不影响学生行定位 |
| `GetStudentCalendarForTeacherAsync_DoesNotAliasRepositoryImagePaths` | 返回的 imagePaths 是拷贝，调用方修改不污染仓储对象 |
| `GetStudentsProgressAsync_TaskCreatorDoesNotRestrictAccess` | 创建教师不限制已由 BFF 完成管辖学生校验后的进度访问 |
| `GetStudentCalendarForTeacherAsync_TaskCreatorDoesNotRestrictReadAccess` | 创建教师不限制已由 BFF 完成管辖学生校验后的只读访问 |
| `GetStudentCalendarForTeacherAsync_StudentNotInBatch_ThrowsNotFound` | 学生不在批次内 → `HOMEWORK_NOT_FOUND` |
| `GetStudentCalendarForTeacherAsync_UsesRequestedStudentRowRegardlessOfCreator` | 按 studentId 定位学生行，不按创建教师拒绝读取 |
| `GetStudentCalendarForTeacherAsync_NonPeriodicHomework_ThrowsNotPeriodic` | 非打卡类型 → `HOMEWORK_NOT_PERIODIC` |
| `GetStudentCalendarForTeacherAsync_HomeworkMissing_ThrowsNotFound` | 作业不存在 → `HOMEWORK_NOT_FOUND` |

端点层（`PeriodicCheckInEndpointsTests`）另覆盖：`studentId` 为空 GUID 时返回 400 且不触达仓储、不同创建教师不影响读取、正常路径返回含 `imagePaths` 的 `CalendarViewModel`。教师与学生的管辖关系由 Teacher Portal BFF 测试覆盖。

#### ReviewPeriodic

| 测试方法 | 覆盖 |
|---------|------|
| `ReviewPeriodic_Success_WritesDailyScores` | FR-15, AC-11 |
| `ReviewPeriodic_ManualOverride_Applied` | FR-15, AC-11 |

### ScoringEngineTests（评分引擎 static method）

| 测试方法 | 覆盖 |
|---------|------|
| `CalculateScore_FullCompletion_NoPenalty` | FR-13, AC-09 |
| `CalculateScore_PartialCompletion_Reduced` | FR-13, AC-10 |
| `CalculateScore_WithPenalty_Deducted` | FR-13 |
| `CalculateScore_AllOnTime_BonusApplied` | FR-13 |
| `CalculateScore_ZeroDays_ZeroScore` | FR-13 |

## FR/AC 映射

| 测试方法 | 验证 FR | 验证 AC |
|---------|---------|---------|
| `CreateHomework_*` | FR-01 | AC-01 |
| `GetHomework_*` | FR-03 | AC-03 |
| `GetList_*` | FR-02 | — |
| `UpdateHomework_*` | FR-04 | — |
| `DeleteHomework_*` | FR-05 | — |
| `SubmitHomework_*` | FR-06 | AC-03 |
| `ReviewHomework_*` | FR-07 | AC-04 |
| `LogProcess_*` | FR-08 | AC-05 |
| `GetHistory_*` | FR-09 | — |
| `CreatePeriodic_*` | FR-10 | AC-06 |
| `DailySubmit_*` | FR-12 | AC-07, AC-08 |
| `GetCalendar_*` | FR-11 | AC-08 |
| `GetProgress_*` | FR-14 | — |
| `ReviewPeriodic_*` | FR-15 | AC-11 |
| `CalculateScore_*` | FR-13 | AC-09, AC-10 |

## 集成测试（规划，未实现）

依赖真实 PostgreSQL + OSS mock：

| 场景 | 覆盖 AC |
|------|---------|
| 创建 Normal 作业 → 提交 → 批阅 完整链路 | AC-01~AC-05 |
| 创建 PeriodicCheckIn → 每日提交 → 评分 → 评审 | AC-06~AC-11 |
| 图片上传 → OSS 路径写入 → 作业提交 | NFR-01 |
| DailySubmit 幂等（同天重复提交覆盖）| NFR-02 |
| 错误码返回符合 02-SPEC §3 | AC-13 |

## 未覆盖项

- **HTTP 端点参数校验**（query/body 绑定）：`NormalHttpEndpointsTests.cs` 已覆盖 Create/Submit/Get/Delete/Update/Review/LogProcess 的错误码与成功信封；`PeriodicCheckInEndpointsTests.cs` 覆盖 BFF 注入的 `teacherId` 缺失或为空时的稳定错误码，以及 DailySubmit 的服务端校验。
- **OSS 真实上传**：集成测试范畴，需 SeaweedFS 容器。
