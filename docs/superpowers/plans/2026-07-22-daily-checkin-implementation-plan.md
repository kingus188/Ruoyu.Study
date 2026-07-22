# 每日打卡任务（PeriodicCheckIn 精简版）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在现有 `ruoyu.homework` 的 `PeriodicCheckIn` 基础上，移除评分/罚分/评审逻辑，精简为"连续 N 天"模式，实现教师指派、学生每日拍照提交、双方查看打卡统计的全栈功能。

**Architecture:** 复用 homework 服务的多态表结构（`homework` + `homework_daily_submission`），通过精简字段和端点实现业务简化；前端复用现有作业本 UI 组件，仅调整表单和统计展示。

**Tech Stack:** .NET 8 / ASP.NET Core / EF Core 8 / PostgreSQL / Vue 3.5 / TypeScript / Vite

## Global Constraints

- 后端使用文件作用域命名空间，移除未用 `using`
- 异步方法加 `Async` 后缀
- 注释/日志/异常消息用英文
- 前端保持 TypeScript 类型完整，避免 `any`
- 不引入新依赖
- 图片上传复用现有 `/api/image/upload-part` 端点
- 测试框架：xUnit
- 每个任务独立可测试，完成后提交

---

## File Structure

| 文件 | 职责 |
|------|------|
| `src/services/ruoyu.homework/src/Database/Entities/HomeworkEntity.cs` | `homework` 表实体，移除 `WindowDays`/`ScoringModel`/`PeriodMode` |
| `src/services/ruoyu.homework/src/Domain/Models/HomeworkModel.cs` | `homework` 领域模型 |
| `src/services/ruoyu.homework/src/Database/Entities/HomeworkDailySubmissionEntity.cs` | 日历提交实体，移除评分相关字段 |
| `src/services/ruoyu.homework/src/Domain/Models/HomeworkDailySubmissionModel.cs` | 日历提交领域模型 |
| `src/services/ruoyu.homework/src/Domain/Models/HomeworkEnums.cs` | 状态常量，只保留 `submitted`/`absent` |
| `src/services/ruoyu.homework/src/Database/DatabaseInitializer.cs` | 新环境 DDL 不再创建已移除字段 |
| `src/services/ruoyu.homework/src/Database/Repositories/HomeworkRepository.cs` | 兄弟任务查询改用 `teacher_id + title + start_date + period_days` |
| `src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkRepository.cs` | 仓储接口 |
| `src/services/ruoyu.homework/src/Database/Repositories/HomeworkDailySubmissionRepository.cs` | 日历提交仓储 |
| `src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkDailySubmissionRepository.cs` | 接口 |
| `src/services/ruoyu.homework/src/Domain/Services/HomeworkDomainService.cs` | 打卡业务逻辑：创建、日历、提交、进度 |
| `src/services/ruoyu.homework/src/Service/PeriodicCheckInEndpoints.cs` | HTTP 端点，移除 review，DTO 精简 |
| `src/teacher_portal/backend/TeacherWebApi/Controllers/AdminHomeworkController.cs` | 删除 review 代理 |
| `src/services/ruoyu.homework/src/Tests/Ruoyu.Study.Homework.Domain.Tests/PeriodicCheckInDomainServiceTests.cs` | 重写打卡领域测试 |
| `src/user_portal/frontend/src/composables/useHomework.ts` | 学生端 API 封装和类型 |
| `src/teacher_portal/frontend/src/composables/useHomework.ts` | 教师端 API 封装和类型 |
| `src/teacher_portal/frontend/src/components/CreateTaskModal.vue` | 教师创建任务表单 |
| `src/teacher_portal/frontend/src/components/TaskProgressModal.vue` | 教师进度统计弹窗 |
| `src/user_portal/frontend/src/components/CalendarGrid.vue` | 学生打卡日历 |
| `src/user_portal/frontend/src/components/DailySubmitModal.vue` | 学生每日签到弹窗 |

---

### Task 1: 精简 Homework 实体与模型

**Files:**
- Modify: `src/services/ruoyu.homework/src/Database/Entities/HomeworkEntity.cs`
- Modify: `src/services/ruoyu.homework/src/Domain/Models/HomeworkModel.cs`

**Interfaces:**
- Consumes: 无
- Produces: `HomeworkEntity` / `HomeworkModel` 不再包含 `PeriodMode`、`WindowDays`、`ScoringModel`

- [ ] **Step 1: 修改 `HomeworkEntity.cs`**

移除以下属性：

```csharp
public string? PeriodMode { get; set; }
public int? WindowDays { get; set; }
public string ScoringModel { get; set; } = null!;
```

保留：

```csharp
public Guid Id { get; set; }
public string StudentId { get; set; } = null!;
public int Subject { get; set; }
public string? Title { get; set; }
public int Status { get; set; }
public DateTimeOffset? Deadline { get; set; }
public DateTimeOffset CreatedAt { get; set; }
public DateTimeOffset? UpdatedAt { get; set; }
public string HomeworkType { get; set; } = null!;
public int? PeriodDays { get; set; }
public DateOnly? StartDate { get; set; }
public Guid? TeacherId { get; set; }
```

- [ ] **Step 2: 修改 `HomeworkModel.cs`**

```csharp
public class HomeworkModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string? Title { get; set; }
    public int Status { get; set; }
    public DateTimeOffset? Deadline { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }

    // PeriodicCheckIn fields
    public string HomeworkType { get; set; } = "Normal";
    public int? PeriodDays { get; set; }
    public DateOnly? StartDate { get; set; }
    public Guid? TeacherId { get; set; }
}
```

- [ ] **Step 3: 编译检查**

Run: `cd src/services/ruoyu.homework && dotnet build src/Ruoyu.Study.Homework.Domain/Ruoyu.Study.Homework.Domain.csproj`
Expected: 可能因其他文件引用旧属性而报错，先记录，后续任务修复。

- [ ] **Step 4: Commit**

```bash
git add src/services/ruoyu.homework/src/Database/Entities/HomeworkEntity.cs
.git add src/services/ruoyu.homework/src/Domain/Models/HomeworkModel.cs
git commit -m "refactor(homework): remove PeriodMode/WindowDays/ScoringModel from homework entity and model"
```

---

### Task 2: 精简 HomeworkDailySubmission 实体与模型

**Files:**
- Modify: `src/services/ruoyu.homework/src/Database/Entities/HomeworkDailySubmissionEntity.cs`
- Modify: `src/services/ruoyu.homework/src/Domain/Models/HomeworkDailySubmissionModel.cs`

**Interfaces:**
- Consumes: 无
- Produces: `HomeworkDailySubmissionEntity` / `HomeworkDailySubmissionModel` 不再包含 `Score`、`Penalty`、`ReviewedBy`、`ReviewedAt`

- [ ] **Step 1: 修改 `HomeworkDailySubmissionEntity.cs`**

移除以下属性：

```csharp
public float? Score { get; set; }
public float Penalty { get; set; }
public Guid? ReviewedBy { get; set; }
public DateTimeOffset? ReviewedAt { get; set; }
```

保留：

```csharp
public Guid Id { get; set; }
public Guid HomeworkId { get; set; }
public Guid StudentId { get; set; }
public DateOnly SubDate { get; set; }
public List<string> ImagePaths { get; set; } = new();
public string Status { get; set; } = SubmissionStatusConstants.Absent;
public DateTimeOffset? SubmittedAt { get; set; }
public DateTimeOffset CreatedAt { get; set; }
public HomeworkEntity Homework { get; set; } = null!;
```

- [ ] **Step 2: 修改 `HomeworkDailySubmissionModel.cs`**

整个文件替换为：

```csharp
using System;

namespace Ruoyu.Study.Homework.Domain.Models;

public class HomeworkDailySubmissionModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public Guid StudentId { get; set; }
    public DateOnly SubDate { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string Status { get; set; } = SubmissionStatusConstants.Absent;
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class CalendarViewModel
{
    public int RequiredDays { get; set; }
    public DateOnly WindowStart { get; set; }
    public DateOnly WindowEnd { get; set; }
    public List<CalendarDayEntry> Submissions { get; set; } = new();
}

public class CalendarDayEntry
{
    public DateOnly Date { get; set; }
    public string Status { get; set; } = SubmissionStatusConstants.Absent; // absent / submitted
    public int ImageCount { get; set; }
}

public class StudentProgressModel
{
    public string StudentId { get; set; } = string.Empty;
    public string? StudentName { get; set; }
    public int ActualDays { get; set; }
    public int RequiredDays { get; set; }
    public double CompletionRate { get; set; }
    public DateOnly? LastSubmittedOn { get; set; }
}

public static class HomeworkTypeConstants
{
    public const string Normal = "Normal";
    public const string PeriodicCheckIn = "PeriodicCheckIn";
    public const string PrintThenSubmit = "PrintThenSubmit"; // reserved
}

public static class SubmissionStatusConstants
{
    public const string Submitted = "submitted";
    public const string Absent = "absent";
}
```

移除了 `DailyScoreInput`、`ScoringResult`、`PeriodModeConstants`、`ScoringModelConstants`。

- [ ] **Step 3: Commit**

```bash
git add src/services/ruoyu.homework/src/Database/Entities/HomeworkDailySubmissionEntity.cs
.git add src/services/ruoyu.homework/src/Domain/Models/HomeworkDailySubmissionModel.cs
git commit -m "refactor(homework): remove score/penalty/review fields from daily submission"
```

---

### Task 3: 确认状态枚举无需修改

**Files:**
- Read-only: `src/services/ruoyu.homework/src/Domain/Models/HomeworkEnums.cs`

**Interfaces:**
- Consumes: 无
- Produces: 确认 `HomeworkStatus` / `ProcessAction` 仍被 Normal 作业使用，不做修改

- [ ] **Step 1: 检查 `HomeworkEnums.cs`**

确认文件内容：

```csharp
public enum HomeworkStatus
{
    Unspecified = 0,
    Pending = 1,
    Submitted = 2,
    Reviewed = 3,
}

public enum ProcessAction
{
    Unspecified = 0,
    Created = 1,
    Submitted = 2,
    Reviewed = 3,
}
```

`Reviewed` 值仍被 Normal 作业批阅流程使用，保持不变。

`SubmissionStatusConstants` 已在 Task 2 中处理。

- [ ] **Step 2: Commit（空提交或跳过）**

本任务无代码变更，无需提交。

```bash
git add src/services/ruoyu.homework/src/Domain/Models/HomeworkEnums.cs
git commit -m "refactor(homework): simplify submission status to submitted/absent"
```

---

### Task 4: 更新数据库初始化 SQL

**Files:**
- Modify: `src/services/ruoyu.homework/src/Database/DatabaseInitializer.cs`

**Interfaces:**
- Consumes: 无
- Produces: 新部署创建的 `homework` 和 `homework_daily_submission` 表不再包含已移除字段

- [ ] **Step 1: 修改 `EnsureHomeworkColumnsAsync` 中的 columns 数组**

从：

```csharp
var columns = new (string Name, string Definition)[]
{
    ("homework_type", "VARCHAR(30) NOT NULL DEFAULT 'Normal'"),
    ("period_mode", "VARCHAR(30) NULL"),
    ("period_days", "INT NULL"),
    ("window_days", "INT NULL"),
    ("start_date", "DATE NULL"),
    ("scoring_model", "VARCHAR(30) NOT NULL DEFAULT 'completion_rate'"),
    ("teacher_id", "UUID NULL"),
};
```

改为：

```csharp
var columns = new (string Name, string Definition)[]
{
    ("homework_type", "VARCHAR(30) NOT NULL DEFAULT 'Normal'"),
    ("period_days", "INT NULL"),
    ("start_date", "DATE NULL"),
    ("teacher_id", "UUID NULL"),
};
```

- [ ] **Step 2: 修改 `homework` 表 DDL**

移除 `period_mode`、`window_days`、`scoring_model` 列。

```sql
CREATE TABLE IF NOT EXISTS homework (
    id uuid NOT NULL,
    student_id character varying(36) NOT NULL,
    subject integer NOT NULL,
    title character varying(200) NULL,
    status integer NOT NULL,
    deadline timestamp with time zone NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NULL,
    homework_type character varying(30) NOT NULL DEFAULT 'Normal',
    period_days integer NULL,
    start_date date NULL,
    teacher_id uuid NULL,
    CONSTRAINT PK_homework PRIMARY KEY (id)
);
```

- [ ] **Step 3: 修改 `homework_daily_submission` 表 DDL**

移除 `score`、`penalty`、`reviewed_by`、`reviewed_at` 列。

```sql
CREATE TABLE IF NOT EXISTS homework_daily_submission (
    id uuid NOT NULL,
    homework_id uuid NOT NULL,
    student_id uuid NOT NULL,
    sub_date date NOT NULL,
    image_paths jsonb NOT NULL DEFAULT '[]',
    status character varying(20) NOT NULL DEFAULT 'absent',
    submitted_at timestamp with time zone NULL,
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT PK_homework_daily_submission PRIMARY KEY (id),
    CONSTRAINT FK_homework_daily_submission_homework
        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE,
    CONSTRAINT UQ_hds_homework_student_date
        UNIQUE (homework_id, student_id, sub_date)
);
CREATE INDEX IF NOT EXISTS idx_hds_calendar
    ON homework_daily_submission (homework_id, student_id, sub_date);
```

注意 `status` 默认值从 `submitted` 改为 `absent`，以反映"未提交"的默认语义。

- [ ] **Step 4: Commit**

```bash
git add src/services/ruoyu.homework/src/Database/DatabaseInitializer.cs
git commit -m "refactor(homework): update DDL to remove scoring/window fields"
```

---

### Task 5: 更新 HomeworkRepository 兄弟任务查询

**Files:**
- Modify: `src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkRepository.cs`
- Modify: `src/services/ruoyu.homework/src/Database/Repositories/HomeworkRepository.cs`

**Interfaces:**
- Consumes: `HomeworkModel`（已移除评分字段）
- Produces: `GetSiblingsByTaskConfigAsync` 匹配条件更新

- [ ] **Step 1: 确认接口签名不变**

```csharp
Task<List<HomeworkModel>> GetSiblingsByTaskConfigAsync(HomeworkModel homework);
```

- [ ] **Step 2: 修改 `UpdateAsync` 移除已废弃字段赋值**

从：

```csharp
entity.PeriodMode = model.PeriodMode;
entity.PeriodDays = model.PeriodDays;
entity.WindowDays = model.WindowDays;
entity.StartDate = model.StartDate;
entity.ScoringModel = model.ScoringModel;
entity.TeacherId = model.TeacherId;
```

改为：

```csharp
entity.PeriodDays = model.PeriodDays;
entity.StartDate = model.StartDate;
entity.TeacherId = model.TeacherId;
```

- [ ] **Step 3: 修改实现中的匹配条件**

从基于 `teacher_id + title + start_date + period_days + window_days + scoring_model` 改为基于 `teacher_id + title + start_date + period_days`。

```csharp
public async Task<List<HomeworkModel>> GetSiblingsByTaskConfigAsync(HomeworkModel homework)
{
    return await _context.Homework
        .Where(h => h.Id != homework.Id
                 && h.HomeworkType == HomeworkTypeConstants.PeriodicCheckIn
                 && h.TeacherId == homework.TeacherId
                 && h.Title == homework.Title
                 && h.StartDate == homework.StartDate
                 && h.PeriodDays == homework.PeriodDays)
        .ToListAsync();
}
```

- [ ] **Step 4: Commit**

```bash
git add src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkRepository.cs
.git add src/services/ruoyu.homework/src/Database/Repositories/HomeworkRepository.cs
git commit -m "refactor(homework): simplify sibling task matching logic"
```

---

### Task 6: 清理 HomeworkDailySubmissionRepository

**Files:**
- Modify: `src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkDailySubmissionRepository.cs`
- Modify: `src/services/ruoyu.homework/src/Database/Repositories/HomeworkDailySubmissionRepository.cs`

**Interfaces:**
- Consumes: 无
- Produces: 接口无评分相关方法

- [ ] **Step 1: 修改 `UpdateAsync` 移除已废弃字段赋值**

从：

```csharp
entity.ImagePaths = model.ImagePaths;
entity.Status = model.Status;
entity.Score = model.Score;
entity.Penalty = model.Penalty;
entity.SubmittedAt = model.SubmittedAt;
entity.ReviewedBy = model.ReviewedBy;
entity.ReviewedAt = model.ReviewedAt;
```

改为：

```csharp
entity.ImagePaths = model.ImagePaths;
entity.Status = model.Status;
entity.SubmittedAt = model.SubmittedAt;
```

- [ ] **Step 2: 检查接口方法**

保留现有方法：

```csharp
Task<HomeworkDailySubmissionModel?> GetAsync(Guid homeworkId, Guid studentId, DateOnly subDate);
Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAndStudentAsync(Guid homeworkId, Guid studentId);
Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAsync(Guid homeworkId);
Task<List<HomeworkDailySubmissionModel>> GetByHomeworkIdsAndStudentAsync(List<Guid> homeworkIds, Guid studentId);
Task<List<HomeworkDailySubmissionModel>> GetByHomeworkIdsAsync(List<Guid> homeworkIds);
Task AddAsync(HomeworkDailySubmissionModel model);
Task UpdateAsync(HomeworkDailySubmissionModel model);
```

- [ ] **Step 3: Commit**

```bash
git add src/services/ruoyu.homework/src/Domain/Repositories/IHomeworkDailySubmissionRepository.cs
.git add src/services/ruoyu.homework/src/Database/Repositories/HomeworkDailySubmissionRepository.cs
git commit -m "refactor(homework): clean daily submission repository interfaces"
```

---

### Task 7: 重构 HomeworkDomainService 打卡逻辑

**Files:**
- Modify: `src/services/ruoyu.homework/src/Domain/Services/HomeworkDomainService.cs`

**Interfaces:**
- Consumes: 精简后的 `HomeworkModel`、`HomeworkDailySubmissionModel`
- Produces:
  - `CreatePeriodicTaskAsync(List<string> studentIds, Guid teacherId, int subject, string? title, int periodDays, DateOnly startDate)`
  - `GetCalendarAsync(Guid homeworkId, Guid studentId)`
  - `DailySubmitAsync(Guid homeworkId, Guid studentId, DateOnly subDate, List<string> imagePaths, int timezoneOffsetMinutes)`
  - `GetStudentsProgressAsync(Guid homeworkId)`

- [ ] **Step 1: 修改 `CreatePeriodicTaskAsync`**

```csharp
public async Task<List<Guid>> CreatePeriodicTaskAsync(
    List<string> studentIds, Guid teacherId, int subject,
    string? title, int periodDays, DateOnly startDate)
{
    if (studentIds == null || studentIds.Count == 0)
        throw new HomeworkValidationException("Student IDs cannot be empty");

    if (periodDays <= 0)
        throw new HomeworkValidationException("Period days must be positive");

    if (subject < 0 || subject > 9)
        throw new HomeworkValidationException("Subject value invalid (valid: 0-9)");

    var homeworkIds = new List<Guid>();

    foreach (var studentId in studentIds)
    {
        var homework = new HomeworkModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Subject = subject,
            Title = title,
            Status = (int)HomeworkStatus.Pending,
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            PeriodDays = periodDays,
            StartDate = startDate,
            TeacherId = teacherId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _homeworkRepository.AddAsync(homework);
        homeworkIds.Add(homework.Id);

        _logger.LogInformation(
            "PeriodicCheckIn homework created: Id={HomeworkId}, Student={StudentId}, Teacher={TeacherId}, Days={PeriodDays}",
            homework.Id, studentId, teacherId, periodDays);
    }

    await _unitOfWork.SaveChangesAsync();
    return homeworkIds;
}
```

- [ ] **Step 2: 修改 `GetCalendarAsync`**

```csharp
public async Task<CalendarViewModel> GetCalendarAsync(Guid homeworkId, Guid studentId)
{
    var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
    if (homework == null)
        throw new HomeworkValidationException("Homework not found");

    if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
        throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

    var submissions = await _dailySubmissionRepository.GetByHomeworkAndStudentAsync(homeworkId, studentId);
    var submissionMap = submissions.ToDictionary(s => s.SubDate);

    var startDate = homework.StartDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
    var periodDays = homework.PeriodDays ?? 0;
    var windowEnd = startDate.AddDays(periodDays - 1);

    var entries = new List<CalendarDayEntry>();
    for (var date = startDate; date <= windowEnd; date = date.AddDays(1))
    {
        var entry = new CalendarDayEntry { Date = date };

        if (submissionMap.TryGetValue(date, out var sub))
        {
            entry.Status = sub.Status;
            entry.ImageCount = sub.ImagePaths.Count;
        }
        else
        {
            entry.Status = SubmissionStatusConstants.Absent;
            entry.ImageCount = 0;
        }

        entries.Add(entry);
    }

    return new CalendarViewModel
    {
        RequiredDays = periodDays,
        WindowStart = startDate,
        WindowEnd = windowEnd,
        Submissions = entries
    };
}
```

- [ ] **Step 3: 修改 `DailySubmitAsync`，增加今日校验和范围校验**

```csharp
public async Task<HomeworkDailySubmissionModel> DailySubmitAsync(
    Guid homeworkId, Guid studentId, DateOnly subDate, List<string> imagePaths, int timezoneOffsetMinutes)
{
    var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
    if (homework == null)
        throw new HomeworkValidationException("Homework not found");

    if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
        throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

    if (homework.StudentId != studentId.ToString())
        throw new HomeworkValidationException("Student is not the owner of this homework");

    var startDate = homework.StartDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
    var periodDays = homework.PeriodDays ?? 0;
    var windowEnd = startDate.AddDays(periodDays - 1);

    if (subDate < startDate || subDate > windowEnd)
        throw new HomeworkValidationException("Submission date is out of task range");

    // Validate subDate equals today in user's local timezone
    var userLocalNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(-timezoneOffsetMinutes));
    var userToday = DateOnly.FromDateTime(userLocalNow.Date);
    if (subDate != userToday)
        throw new HomeworkValidationException("Can only submit for today");

    var existing = await _dailySubmissionRepository.GetAsync(homeworkId, studentId, subDate);

    if (existing != null)
    {
        existing.ImagePaths = imagePaths;
        existing.SubmittedAt = DateTimeOffset.UtcNow;
        existing.Status = SubmissionStatusConstants.Submitted;
        await _dailySubmissionRepository.UpdateAsync(existing);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation(
            "DailySubmit upsert: Homework={HomeworkId}, Student={StudentId}, Date={SubDate}",
            homeworkId, studentId, subDate);
        return existing;
    }

    var submission = new HomeworkDailySubmissionModel
    {
        Id = Guid.NewGuid(),
        HomeworkId = homeworkId,
        StudentId = studentId,
        SubDate = subDate,
        ImagePaths = imagePaths,
        Status = SubmissionStatusConstants.Submitted,
        SubmittedAt = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow
    };

    await _dailySubmissionRepository.AddAsync(submission);

    // Update homework status to Submitted on first daily submit
    if (homework.Status == (int)HomeworkStatus.Pending)
    {
        homework.Status = (int)HomeworkStatus.Submitted;
        homework.UpdatedAt = DateTimeOffset.UtcNow;
        await _homeworkRepository.UpdateAsync(homework);
    }

    await _unitOfWork.SaveChangesAsync();

    _logger.LogInformation(
        "DailySubmit created: Homework={HomeworkId}, Student={StudentId}, Date={SubDate}",
        homeworkId, studentId, subDate);
    return submission;
}
```

- [ ] **Step 4: 修改 `GetStudentsProgressAsync`**

```csharp
public async Task<List<StudentProgressModel>> GetStudentsProgressAsync(Guid homeworkId)
{
    var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
    if (homework == null)
        throw new HomeworkValidationException("Homework not found");

    if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
        throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

    var siblings = await _homeworkRepository.GetSiblingsByTaskConfigAsync(homework);
    var siblingHomeworkIds = siblings.Select(h => h.Id).ToList();

    var submissions = await _dailySubmissionRepository.GetByHomeworkIdsAsync(siblingHomeworkIds);

    var periodDays = homework.PeriodDays ?? 0;
    var studentGroups = submissions.GroupBy(s => s.StudentId);

    var result = new List<StudentProgressModel>();

    foreach (var group in studentGroups)
    {
        var studentSubmissions = group.ToList();
        var actualDays = studentSubmissions.Count(s => s.Status == SubmissionStatusConstants.Submitted);
        var completionRate = periodDays > 0 ? (double)actualDays / periodDays : 0;

        result.Add(new StudentProgressModel
        {
            StudentId = group.Key.ToString(),
            ActualDays = actualDays,
            RequiredDays = periodDays,
            CompletionRate = Math.Round(completionRate, 4),
            LastSubmittedOn = studentSubmissions
                .Where(s => s.SubmittedAt.HasValue)
                .OrderByDescending(s => s.SubDate)
                .Select(s => s.SubDate)
                .FirstOrDefault()
        });
    }

    return result;
}
```

- [ ] **Step 5: 删除 `ReviewPeriodicAsync` 和 `CalculateScore`**

从 `HomeworkDomainService.cs` 中完全移除这两个方法。

- [ ] **Step 6: 更新 `CalendarDayEntry` 和 `StudentProgressModel`**

确保 `CalendarDayEntry` 不再包含 `Score`、`Penalty`；`StudentProgressModel` 不再包含 `FinalScore`、`Status`。

```csharp
public class CalendarDayEntry
{
    public DateOnly Date { get; set; }
    public string Status { get; set; } = SubmissionStatusConstants.Absent;
    public int ImageCount { get; set; }
}

public class StudentProgressModel
{
    public string StudentId { get; set; } = string.Empty;
    public string? StudentName { get; set; }
    public int ActualDays { get; set; }
    public int RequiredDays { get; set; }
    public double CompletionRate { get; set; }
    public DateOnly? LastSubmittedOn { get; set; }
}
```

- [ ] **Step 7: Commit**

```bash
git add src/services/ruoyu.homework/src/Domain/Services/HomeworkDomainService.cs
git commit -m "refactor(homework): simplify periodic check-in domain logic and remove scoring"
```

---

### Task 8: 更新 PeriodicCheckIn HTTP 端点

**Files:**
- Modify: `src/services/ruoyu.homework/src/Service/PeriodicCheckInEndpoints.cs`

**Interfaces:**
- Consumes: 精简后的 `HomeworkDomainService`
- Produces: 新的端点契约（无 review，DTO 精简）

- [ ] **Step 1: 修改 DTO `CreatePeriodicTaskRequest`**

```csharp
public class CreatePeriodicTaskRequest
{
    public List<string> StudentIds { get; set; } = new();
    public Guid? TeacherId { get; set; }
    public int Subject { get; set; }
    public string? Title { get; set; }
    public int PeriodDays { get; set; }
    public DateOnly StartDate { get; set; }
}
```

- [ ] **Step 2: 修改 DTO `DailySubmitRequest`**

```csharp
public class DailySubmitRequest
{
    public Guid StudentId { get; set; }
    public DateOnly SubDate { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public int TimezoneOffsetMinutes { get; set; }
}
```

- [ ] **Step 3: 删除 `ReviewPeriodicRequest` 和 `ReviewPeriodic` 端点**

从文件中移除 `ReviewPeriodicRequest` 类和 `ReviewPeriodic` 方法，并在 `MapPeriodicCheckInEndpoints` 中移除对应路由注册。

- [ ] **Step 4: 更新端点映射**

```csharp
public static void MapPeriodicCheckInEndpoints(this WebApplication app)
{
    var admin = app.MapGroup("/api/admin/homework");
    var student = app.MapGroup("/api/student/homework");

    admin.MapPost("/periodic", CreatePeriodicTask);
    admin.MapGet("/{id:guid}/students-progress", GetStudentsProgress);

    student.MapGet("/{id:guid}/calendar", GetCalendar);
    student.MapPost("/{id:guid}/daily-submit", DailySubmit);
}
```

- [ ] **Step 5: 更新 `CreatePeriodicTask` handler**

```csharp
private static async Task<IResult> CreatePeriodicTask(
    [FromBody] CreatePeriodicTaskRequest request,
    HttpContext httpContext,
    HomeworkDomainService service)
{
    try
    {
        var teacherId = ResolveTeacherId(httpContext, request.TeacherId);

        var homeworkIds = await service.CreatePeriodicTaskAsync(
            request.StudentIds,
            teacherId,
            request.Subject,
            request.Title,
            request.PeriodDays,
            request.StartDate);

        return Results.Ok(new { homework_ids = homeworkIds.ConvertAll(id => id.ToString()) });
    }
    catch (HomeworkValidationException ex)
    {
        return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_VALIDATION_ERROR" });
    }
}
```

- [ ] **Step 6: 更新 `DailySubmit` handler**

```csharp
private static async Task<IResult> DailySubmit(
    Guid id, [FromBody] DailySubmitRequest request, HomeworkDomainService service)
{
    try
    {
        var submission = await service.DailySubmitAsync(
            id, request.StudentId, request.SubDate, request.ImagePaths, request.TimezoneOffsetMinutes);
        return Results.Ok(submission);
    }
    catch (HomeworkValidationException ex)
    {
        if (ex.Message.Contains("not found"))
            return Results.NotFound(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_FOUND" });
        if (ex.Message.Contains("not the owner"))
            return Results.Json(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_OWNER" }, statusCode: 403);
        if (ex.Message.Contains("out of task range"))
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_OUT_OF_RANGE" });
        if (ex.Message.Contains("Can only submit for today"))
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_TODAY" });
        return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_PERIODIC" });
    }
}
```

- [ ] **Step 7: Commit**

```bash
git add src/services/ruoyu.homework/src/Service/PeriodicCheckInEndpoints.cs
git commit -m "refactor(homework): simplify periodic endpoints and remove review API"
```

---

### Task 9: 清理教师 BFF 中的 Review 代理

**Files:**
- Modify: `src/teacher_portal/backend/TeacherWebApi/Controllers/AdminHomeworkController.cs`

**Interfaces:**
- Consumes: 无
- Produces: 教师 BFF 不再暴露 review 端点

- [ ] **Step 1: 删除 `ReviewPeriodic` action**

移除以下方法：

```csharp
// POST /api/admin/homework/{id}/review/{studentId} — 教师评审打卡
[HttpPost("{id:guid}/review/{studentId:guid}")]
public async Task<IActionResult> ReviewPeriodic(Guid id, Guid studentId, CancellationToken ct)
{
    ...
}
```

- [ ] **Step 2: Commit**

```bash
git add src/teacher_portal/backend/TeacherWebApi/Controllers/AdminHomeworkController.cs
git commit -m "refactor(teacher-portal): remove periodic review BFF proxy"
```

---

### Task 10: 重写后端打卡领域测试

**Files:**
- Modify: `src/services/ruoyu.homework/src/Tests/Ruoyu.Study.Homework.Domain.Tests/PeriodicCheckInDomainServiceTests.cs`

**Interfaces:**
- Consumes: 精简后的 `HomeworkDomainService`
- Produces: 通过测试验证打卡核心逻辑

测试使用项目现有风格：xUnit + Moq + FluentAssertions。

- [ ] **Step 1: 更新构造函数和字段**

保留原有 Moq 字段和 `_service` 初始化：

```csharp
private readonly Mock<IHomeworkRepository> _mockHomeworkRepo;
private readonly Mock<IHomeworkDetailRepository> _mockDetailRepo;
private readonly Mock<IHomeworkProcessLogRepository> _mockLogRepo;
private readonly Mock<IHomeworkDailySubmissionRepository> _mockDailySubRepo;
private readonly Mock<IUnitOfWork> _mockUow;
private readonly Mock<ILogger<HomeworkDomainService>> _mockLogger;
private readonly HomeworkDomainService _service;
```

- [ ] **Step 2: 删除 CalculateScore 相关测试**

移除整个 `#region CalculateScore — Scoring Engine` 区块。

- [ ] **Step 3: 重写创建任务测试**

```csharp
[Fact]
public async Task CreatePeriodicTaskAsync_WithValidData_CreatesHomeworkPerStudent()
{
    var studentIds = new List<string> { "student-1", "student-2" };
    var teacherId = Guid.NewGuid();

    var result = await _service.CreatePeriodicTaskAsync(
        studentIds, teacherId, 1, "Daily English", 10, new DateOnly(2026, 7, 1));

    result.Should().HaveCount(2);
    _mockHomeworkRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkModel>()), Times.Exactly(2));
    _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
}

[Fact]
public async Task CreatePeriodicTaskAsync_EmptyStudentIds_ThrowsValidation()
{
    var act = () => _service.CreatePeriodicTaskAsync(
        new List<string>(), Guid.NewGuid(), 1, "Test", 10, new DateOnly(2026, 7, 1));

    await act.Should().ThrowAsync<HomeworkValidationException>()
        .WithMessage("*Student IDs*");
}

[Fact]
public async Task CreatePeriodicTaskAsync_InvalidPeriodDays_ThrowsValidation()
{
    var act = () => _service.CreatePeriodicTaskAsync(
        new List<string> { "s1" }, Guid.NewGuid(), 1, "Test", 0, new DateOnly(2026, 7, 1));

    await act.Should().ThrowAsync<HomeworkValidationException>()
        .WithMessage("*Period days*");
}
```

- [ ] **Step 4: 重写日历视图测试**

```csharp
[Fact]
public async Task GetCalendarAsync_ReturnsCorrectDayEntries()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var startDate = new DateOnly(2026, 7, 1);
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        StartDate = startDate,
        PeriodDays = 3
    };

    var submissions = new List<HomeworkDailySubmissionModel>
    {
        new()
        {
            HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1),
            Status = SubmissionStatusConstants.Submitted, ImagePaths = new List<string> { "a.jpg" }
        }
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
    _mockDailySubRepo.Setup(x => x.GetByHomeworkAndStudentAsync(homeworkId, studentId))
        .ReturnsAsync(submissions);

    var result = await _service.GetCalendarAsync(homeworkId, studentId);

    result.RequiredDays.Should().Be(3);
    result.WindowStart.Should().Be(startDate);
    result.WindowEnd.Should().Be(new DateOnly(2026, 7, 3));
    result.Submissions.Should().HaveCount(3);

    result.Submissions[0].Status.Should().Be(SubmissionStatusConstants.Submitted);
    result.Submissions[0].ImageCount.Should().Be(1);
    result.Submissions[1].Status.Should().Be(SubmissionStatusConstants.Absent);
    result.Submissions[2].Status.Should().Be(SubmissionStatusConstants.Absent);
}
```

- [ ] **Step 5: 重写今日提交成功测试**

```csharp
[Fact]
public async Task DailySubmitAsync_TodayWithinRange_CreatesSubmissionAndSetsStatus()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        StudentId = studentId.ToString(),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        StartDate = today,
        PeriodDays = 3,
        Status = (int)HomeworkStatus.Pending
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
    _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, today))
        .ReturnsAsync((HomeworkDailySubmissionModel?)null);

    var result = await _service.DailySubmitAsync(
        homeworkId, studentId, today, new List<string> { "img1.jpg" }, 0);

    result.Should().NotBeNull();
    result.Status.Should().Be(SubmissionStatusConstants.Submitted);
    result.ImagePaths.Should().HaveCount(1);
    homework.Status.Should().Be((int)HomeworkStatus.Submitted);
    _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
}
```

- [ ] **Step 6: 重写非今天提交失败测试**

```csharp
[Fact]
public async Task DailySubmitAsync_Yesterday_ThrowsValidation()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    var yesterday = today.AddDays(-1);
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        StudentId = studentId.ToString(),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        StartDate = yesterday,
        PeriodDays = 3
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

    var act = () => _service.DailySubmitAsync(
        homeworkId, studentId, yesterday, new List<string> { "img.jpg" }, 0);

    await act.Should().ThrowAsync<HomeworkValidationException>()
        .WithMessage("*Can only submit for today*");
}
```

- [ ] **Step 7: 重写超出范围提交失败测试**

```csharp
[Fact]
public async Task DailySubmitAsync_OutOfRange_ThrowsValidation()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        StudentId = studentId.ToString(),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        StartDate = today,
        PeriodDays = 3
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

    var act = () => _service.DailySubmitAsync(
        homeworkId, studentId, today.AddDays(5), new List<string> { "img.jpg" }, 0);

    await act.Should().ThrowAsync<HomeworkValidationException>()
        .WithMessage("*out of task range*");
}
```

- [ ] **Step 8: 重写幂等覆盖测试**

```csharp
[Fact]
public async Task DailySubmitAsync_ExistingSubmission_UpdatesIdempotently()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        StudentId = studentId.ToString(),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        StartDate = today,
        PeriodDays = 3
    };

    var existing = new HomeworkDailySubmissionModel
    {
        Id = Guid.NewGuid(),
        HomeworkId = homeworkId,
        StudentId = studentId,
        SubDate = today,
        ImagePaths = new List<string> { "old.jpg" },
        Status = SubmissionStatusConstants.Submitted
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
    _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, today))
        .ReturnsAsync(existing);

    var result = await _service.DailySubmitAsync(
        homeworkId, studentId, today, new List<string> { "new1.jpg", "new2.jpg" }, 0);

    result.ImagePaths.Should().HaveCount(2);
    result.ImagePaths.Should().Contain("new1.jpg");
    _mockDailySubRepo.Verify(x => x.UpdateAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
    _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Never);
}
```

- [ ] **Step 9: 重写进度统计测试**

```csharp
[Fact]
public async Task GetStudentsProgressAsync_CalculatesProgressCorrectly()
{
    var homeworkId = Guid.NewGuid();
    var studentId = Guid.NewGuid();
    var teacherId = Guid.NewGuid();
    var homework = new HomeworkModel
    {
        Id = homeworkId,
        StudentId = studentId.ToString(),
        TeacherId = teacherId,
        Title = "10-day vocab",
        StartDate = new DateOnly(2026, 7, 1),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        PeriodDays = 10,
        Status = (int)HomeworkStatus.Pending
    };

    var submissions = new List<HomeworkDailySubmissionModel>
    {
        new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
    _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework)).ReturnsAsync(new List<HomeworkModel> { homework });
    _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homeworkId)))).ReturnsAsync(submissions);

    var result = await _service.GetStudentsProgressAsync(homeworkId);

    result.Should().HaveCount(1);
    result[0].StudentId.Should().Be(studentId.ToString());
    result[0].ActualDays.Should().Be(3);
    result[0].CompletionRate.Should().BeApproximately(0.3, 0.01);
    result[0].LastSubmittedOn.Should().Be(new DateOnly(2026, 7, 3));
}

[Fact]
public async Task GetStudentsProgressAsync_MultipleStudentsInBatch_ReturnsAllStudents()
{
    var teacherId = Guid.NewGuid();
    var student1Id = Guid.NewGuid();
    var student2Id = Guid.NewGuid();
    var homework1Id = Guid.NewGuid();
    var homework2Id = Guid.NewGuid();

    var homework1 = new HomeworkModel
    {
        Id = homework1Id,
        StudentId = student1Id.ToString(),
        TeacherId = teacherId,
        Title = "10-day vocab",
        StartDate = new DateOnly(2026, 7, 1),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        PeriodDays = 10,
        Status = (int)HomeworkStatus.Pending
    };
    var homework2 = new HomeworkModel
    {
        Id = homework2Id,
        StudentId = student2Id.ToString(),
        TeacherId = teacherId,
        Title = "10-day vocab",
        StartDate = new DateOnly(2026, 7, 1),
        HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
        PeriodDays = 10,
        Status = (int)HomeworkStatus.Pending
    };

    var siblings = new List<HomeworkModel> { homework1, homework2 };

    var submissions = new List<HomeworkDailySubmissionModel>
    {
        new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
    };

    _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homework1Id)).ReturnsAsync(homework1);
    _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework1)).ReturnsAsync(siblings);
    _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homework1Id) && l.Contains(homework2Id))))
        .ReturnsAsync(submissions);

    var result = await _service.GetStudentsProgressAsync(homework1Id);

    result.Should().HaveCount(2);
    result.Should().Contain(p => p.StudentId == student1Id.ToString() && p.ActualDays == 2);
    result.Should().Contain(p => p.StudentId == student2Id.ToString() && p.ActualDays == 3);
    result.Single(p => p.StudentId == student1Id.ToString()).CompletionRate.Should().BeApproximately(0.2, 0.01);
    result.Single(p => p.StudentId == student2Id.ToString()).CompletionRate.Should().BeApproximately(0.3, 0.01);
}
```

- [ ] **Step 10: 运行测试**

Run: `cd src/services/ruoyu.homework && dotnet test src/Tests/Ruoyu.Study.Homework.Domain.Tests/Ruoyu.Study.Homework.Domain.Tests.csproj --filter "FullyQualifiedName~PeriodicCheckIn"`
Expected: All tests pass.

- [ ] **Step 11: Commit**

```bash
git add src/services/ruoyu.homework/src/Tests/Ruoyu.Study.Homework.Domain.Tests/PeriodicCheckInDomainServiceTests.cs
git commit -m "test(homework): rewrite periodic check-in domain tests"
```

---

### Task 11: 更新学生前端类型与 API 封装

**Files:**
- Modify: `src/user_portal/frontend/src/composables/useHomework.ts`

**Interfaces:**
- Consumes: 后端精简后的日历/提交响应
- Produces: `CalendarDay` 无 score/penalty；`dailySubmit` 增加时区参数

- [ ] **Step 1: 修改 `CalendarDay` 类型**

```typescript
export interface CalendarDay {
  date: string
  status: CalendarDayStatus
  imageCount: number
}
```

- [ ] **Step 2: 修改 `CalendarDayStatus` 类型**

```typescript
export type CalendarDayStatus = 'absent' | 'submitted'
```

- [ ] **Step 3: 修改 `dailySubmit` 方法**

```typescript
const dailySubmit = async (
  id: string,
  body: { date: string; imagePaths: string[] }
): Promise<HomeworkResult<{ submissionId: string }>> => {
  const studentId = getStudentId()
  const timezoneOffsetMinutes = new Date().getTimezoneOffset()
  const response = await apiFetch(`/api/student/homework/${id}/daily-submit`, {
    method: 'POST',
    body: JSON.stringify({
      studentId,
      subDate: body.date,
      imagePaths: body.imagePaths,
      timezoneOffsetMinutes,
    }),
  })
  const result = await response.json()

  if (response.ok && result.success) {
    return { success: true, data: result.data }
  }
  return {
    success: false,
    errorCode: result.errorCode,
    message: getHomeworkErrorMessage(result.errorCode, result.message || '打卡签到失败'),
  }
}
```

- [ ] **Step 4: Commit**

```bash
git add src/user_portal/frontend/src/composables/useHomework.ts
git commit -m "refactor(user-portal): simplify homework types and add timezone offset"
```

---

### Task 12: 更新教师前端类型与创建任务表单

**Files:**
- Modify: `src/teacher_portal/frontend/src/composables/useHomework.ts`
- Modify: `src/teacher_portal/frontend/src/components/CreateTaskModal.vue`

**Interfaces:**
- Consumes: 后端精简后的创建请求
- Produces: `PeriodicTaskPayload` 精简；创建表单只保留必要字段

- [ ] **Step 1: 修改教师端 `PeriodicTaskPayload`**

```typescript
export interface PeriodicTaskPayload {
  studentIds: string[]
  subject: number
  title: string
  periodDays: number
  startDate: string
}
```

- [ ] **Step 2: 修改 `createPeriodicTask` 方法**

```typescript
const createPeriodicTask = async (payload: PeriodicTaskPayload): Promise<{ success: boolean; homeworkIds?: string[]; errorCode?: string; message?: string }> => {
  const response = await apiFetch('/api/admin/homework/periodic', {
    method: 'POST',
    body: JSON.stringify({
      studentIds: payload.studentIds,
      subject: payload.subject,
      title: payload.title,
      periodDays: payload.periodDays,
      startDate: payload.startDate,
    }),
  })

  const result = await response.json()

  if (response.ok) {
    const ids: string[] = result.homework_ids ?? result.homeworkIds ?? []
    return { success: true, homeworkIds: ids }
  }

  return {
    success: false,
    errorCode: result.errorCode,
    message: getHomeworkErrorMessage(result.errorCode, result.message || '创建打卡任务失败'),
  }
}
```

- [ ] **Step 3: 修改 `CreateTaskModal.vue` script**

移除类型导入：

```typescript
import { useHomework, type TaskType } from '@/composables/useHomework'
```

移除字段：

```typescript
const periodMode = ref<PeriodMode>('window_grace')
const windowDays = ref<number>(10)
const scoringModel = ref<ScoringModel>('completion_rate')
```

初始化默认值：

```typescript
const periodDays = ref<number>(7)
const startDate = ref('')
```

在 `onMounted` 或初始化时设置默认开始日期为今天：

```typescript
const todayStr = computed(() => {
  const d = new Date()
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
})

watch(() => props.visible, (newVal) => {
  if (newVal) {
    resultPanel.value = null
    isSubmitting.value = false
    if (!startDate.value) startDate.value = todayStr.value
  }
})
```

修改 `canSubmit`：

```typescript
const canSubmit = computed(() => {
  if (selectedStudentIds.value.length === 0) return false
  if (teacherSubjects.value.length > 1 && selectedSubjectValue.value === null) return false
  if (!title.value.trim()) return false
  if (taskType.value === 'periodic') {
    if (periodDays.value < 1) return false
    if (!startDate.value) return false
  }
  return true
})
```

修改提交调用：

```typescript
const result = await createPeriodicTask({
  studentIds: selectedStudentIds.value,
  subject,
  title: title.value.trim(),
  periodDays: periodDays.value,
  startDate: startDate.value,
})
```

- [ ] **Step 4: 修改 `CreateTaskModal.vue` template**

移除"打卡模式"选择块、"窗口天数"输入、"评分模式"选择块。

保留并调整：

```html
<div class="form-row">
  <div class="form-section form-col">
    <div class="section-label">
      <span>连续天数 <span class="required-mark">*</span></span>
    </div>
    <input
      v-model.number="periodDays"
      type="number"
      min="1"
      class="text-input"
      placeholder="如 10"
    />
  </div>
</div>

<div class="form-section">
  <div class="section-label">
    <span>开始日期 <span class="required-mark">*</span></span>
  </div>
  <input
    v-model="startDate"
    type="date"
    class="text-input"
  />
</div>
```

- [ ] **Step 5: Commit**

```bash
git add src/teacher_portal/frontend/src/composables/useHomework.ts
.git add src/teacher_portal/frontend/src/components/CreateTaskModal.vue
git commit -m "refactor(teacher-portal): simplify periodic task creation form"
```

---

### Task 13: 更新教师进度统计弹窗

**Files:**
- Modify: `src/teacher_portal/frontend/src/components/TaskProgressModal.vue`
- Modify: `src/teacher_portal/frontend/src/composables/useHomework.ts`

**Interfaces:**
- Consumes: 精简后的 `StudentProgress`（无 finalScore/status）
- Produces: 进度表只展示天数、完成率、最后提交

- [ ] **Step 1: 修改 `StudentProgress` 类型**

```typescript
export interface StudentProgress {
  studentId: string
  studentName: string
  actualDays: number
  requiredDays: number
  completionRate: number
  lastSubmittedOn: string | null
}
```

- [ ] **Step 2: 修改 `TaskProgressModal.vue` table head**

```html
<div class="table-head">
  <div class="col-name">学生</div>
  <div class="col-days">天数</div>
  <div class="col-rate">完成率</div>
  <div class="col-last">最后提交</div>
</div>
```

- [ ] **Step 3: 修改 table body row**

```html
<div v-for="item in resolvedProgressList" :key="item.studentId" class="table-row">
  <div class="col-name">
    <span class="student-avatar">{{ getAvatarText(item.studentName) }}</span>
    <span class="student-name-text">{{ item.studentName || '未知' }}</span>
  </div>
  <div class="col-days">
    <span class="days-value">{{ item.actualDays }}/{{ item.requiredDays }}</span>
  </div>
  <div class="col-rate">
    <div class="rate-bar-wrapper">
      <div class="rate-bar">
        <div class="rate-bar-fill" :style="{ width: `${Math.min(100, item.completionRate * 100)}%`" :class="getRateClass(item.completionRate * 100)"></div>
      </div>
      <span class="rate-text">{{ (item.completionRate * 100).toFixed(0) }}%</span>
    </div>
  </div>
  <div class="col-last">
    <span class="last-text">{{ item.lastSubmittedOn ? formatDate(item.lastSubmittedOn) : '—' }}</span>
  </div>
</div>
```

- [ ] **Step 4: 删除 `col-score` 和 `col-status` 相关样式和辅助函数**

移除 `getScoreClass`、`getStatusClass`、`getStatusText` 函数，以及对应样式。

- [ ] **Step 5: Commit**

```bash
git add src/teacher_portal/frontend/src/components/TaskProgressModal.vue
.git add src/teacher_portal/frontend/src/composables/useHomework.ts
git commit -m "refactor(teacher-portal): simplify progress modal, remove score/status columns"
```

---

### Task 14: 更新学生打卡日历

**Files:**
- Modify: `src/user_portal/frontend/src/components/CalendarGrid.vue`

**Interfaces:**
- Consumes: 精简后的 `CalendarDay`
- Produces: 只展示 submitted/absent，未来日期不可点，显示完成率

- [ ] **Step 1: 修改顶部统计**

```html
<div class="calendar-header">
  <div class="header-stat">
    <span class="stat-label">要求天数</span>
    <span class="stat-value">{{ requiredDays }}</span>
  </div>
  <div class="header-stat">
    <span class="stat-label">已完成</span>
    <span class="stat-value" :class="{ complete: actualDays >= requiredDays }">{{ actualDays }}</span>
  </div>
  <div class="header-stat">
    <span class="stat-label">完成率</span>
    <span class="stat-value">{{ completionRateText }}</span>
  </div>
  <div class="header-stat">
    <span class="stat-label">今日</span>
    <span class="stat-value">{{ todayStr }}</span>
  </div>
</div>
```

- [ ] **Step 2: 修改 computed 属性**

```typescript
const requiredDays = computed(() => calendarDays.value.length)

const actualDays = computed(() => {
  return calendarDays.value.filter(d => d.status === 'submitted').length
})

const completionRateText = computed(() => {
  if (requiredDays.value === 0) return '0%'
  return `${Math.round((actualDays.value / requiredDays.value) * 100)}%`
})
```

- [ ] **Step 3: 修改日历格子渲染**

```html
<button
  v-for="day in calendarCells"
  :key="day.date"
  class="day-cell"
  :class="[`status-${day.status}`, { today: day.isToday, disabled: day.isFuture || day.isPast }"
  :disabled="day.isFuture || day.isPast"
  @click="onDayClick(day)"
>
  <span class="day-number">{{ day.dayOfMonth }}</span>
  <span v-if="day.imageCount > 0" class="day-badge">{{ day.imageCount }}</span>
  <span v-else-if="day.status === 'submitted'" class="day-check">✓</span>
</button>
```

- [ ] **Step 4: 禁用过去日期点击**

```typescript
interface CalendarCell extends CalendarDay {
  isToday: boolean
  isFuture: boolean
  isPast: boolean
  dayOfMonth: number
}

const calendarCells = computed<CalendarCell[]>(() => {
  return calendarDays.value.map(d => {
    const parts = d.date.split('-')
    const dayNum = parseInt(parts[2], 10) || 0
    return {
      ...d,
      isToday: d.date === todayDateStr.value,
      isFuture: d.date > todayDateStr.value,
      isPast: d.date < todayDateStr.value,
      dayOfMonth: dayNum,
    }
  })
})
```

- [ ] **Step 5: 修改图例**

```html
<div class="calendar-legend">
  <span class="legend-item"><span class="legend-dot status-submitted"></span>已提交</span>
  <span class="legend-item"><span class="legend-dot status-absent"></span>未提交</span>
</div>
```

- [ ] **Step 6: Commit**

```bash
git add src/user_portal/frontend/src/components/CalendarGrid.vue
git commit -m "refactor(user-portal): simplify calendar grid to submitted/absent only"
```

---

### Task 15: 更新学生每日签到弹窗为多图上传

**Files:**
- Modify: `src/user_portal/frontend/src/components/DailySubmitModal.vue`

**Interfaces:**
- Consumes: 现有 `/api/image/upload-part` 端点
- Produces: 支持最多 9 张图片，可拍照或从相册选择

- [ ] **Step 1: 修改 template 为多图上传**

```html
<div class="form-section">
  <div class="section-label">
    <span>签到图片 <span class="required-mark">*</span></span>
    <span class="section-count">{{ imageItems.length }}/9</span>
  </div>

  <div class="upload-grid">
    <div v-for="(item, index) in imageItems" :key="index" class="preview-item">
      <img :src="item.previewUrl" alt="预览" />
      <div v-if="item.status === 'uploading'" class="upload-status uploading">上传中...</div>
      <button v-else-if="item.status === 'error'" class="upload-status error" @click="retryUpload(item)">重试</button>
      <button class="remove-btn" @click="removeImage(index)">×</button>
    </div>

    <button
      v-if="imageItems.length < 9"
      class="add-btn"
      :disabled="isUploading"
      @click="triggerFileInput"
    >
      <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
        <polyline points="17 8 12 3 7 8"/>
        <line x1="12" y1="3" x2="12" y2="15"/>
      </svg>
      <span>添加图片</span>
    </button>
    <input ref="fileInputRef" type="file" accept="image/*" multiple class="file-input" @change="handleFileChange" />
  </div>
</div>
```

- [ ] **Step 2: 修改 script 为数组模式**

```typescript
interface ImageItem {
  file: File
  previewUrl: string
  ossPath: string | null
  status: 'uploading' | 'done' | 'error'
}

const fileInputRef = ref<HTMLInputElement | null>(null)
const imageItems = ref<ImageItem[]>([])
const isUploading = ref(false)
const isSubmitting = ref(false)

const canSubmit = computed(() => {
  return imageItems.value.length > 0
    && imageItems.value.every(i => i.status === 'done' && i.ossPath)
})

watch(() => props.visible, (val) => {
  if (val) {
    imageItems.value = []
  }
})

const triggerFileInput = () => {
  fileInputRef.value?.click()
}

const handleFileChange = async (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || []).filter(f => f.type.startsWith('image/'))
  input.value = ''

  const remainingSlots = 9 - imageItems.value.length
  const toUpload = files.slice(0, remainingSlots)

  for (const file of toUpload) {
    const previewUrl = URL.createObjectURL(file)
    const item: ImageItem = { file, previewUrl, ossPath: null, status: 'uploading' }
    imageItems.value.push(item)
    await uploadImage(item)
  }
}

const uploadImage = async (item: ImageItem) => {
  try {
    const formData = new FormData()
    formData.append('image', item.file)

    const response = await apiFetch('/api/image/upload-part', {
      method: 'POST',
      body: formData,
    })

    if (!response.ok) {
      item.status = 'error'
      return
    }

    const result = await response.json()
    item.ossPath = result.ossPath
    item.status = 'done'
  } catch {
    item.status = 'error'
  }
}

const retryUpload = async (item: ImageItem) => {
  item.status = 'uploading'
  item.ossPath = null
  await uploadImage(item)
}

const removeImage = (index: number) => {
  const item = imageItems.value[index]
  URL.revokeObjectURL(item.previewUrl)
  imageItems.value.splice(index, 1)
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value) return

  isSubmitting.value = true
  try {
    const imagePaths = imageItems.value.map(i => i.ossPath!)
    const result = await dailySubmit(props.homeworkId, {
      date: props.date,
      imagePaths,
    })

    if (result.success) {
      showToast('签到成功', 'success')
      emit('submitted')
      emit('close')
    } else {
      showToast(result.message || '签到失败', 'warning')
    }
  } catch {
    showToast('签到失败，请稍后重试', 'warning')
  } finally {
    isSubmitting.value = false
  }
}
```

- [ ] **Step 3: 更新样式**

将 `.preview-single` 改为 `.upload-grid` 网格布局，`.preview-item` 固定宽高比。

```css
.upload-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 8px;
}

.preview-item {
  position: relative;
  aspect-ratio: 1;
  border-radius: var(--radius-md);
  overflow: hidden;
  border: 1px solid var(--color-border);
}

.preview-item img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
```

- [ ] **Step 4: Commit**

```bash
git add src/user_portal/frontend/src/components/DailySubmitModal.vue
git commit -m "feat(user-portal): support multi-image daily check-in upload"
```

---

### Task 16: 后端构建与测试

**Files:**
- All modified in `src/services/ruoyu.homework`

**Interfaces:**
- Consumes: 所有后端改动
- Produces: 编译通过，测试通过

- [ ] **Step 1: 构建 Homework 服务**

Run: `cd src/services/ruoyu.homework && dotnet build src/Ruoyu.Study.Homework.Service/Ruoyu.Study.Homework.Service.csproj`
Expected: Build succeeded.

- [ ] **Step 2: 运行 Homework 测试**

Run: `cd src/services/ruoyu.homework && dotnet test src/Tests/Ruoyu.Study.Homework.Domain.Tests/Ruoyu.Study.Homework.Domain.Tests.csproj`
Expected: All tests pass.

- [ ] **Step 3: Commit（如修复了构建问题）**

```bash
git add -A
git commit -m "fix(homework): resolve build issues after simplification"
```

---

### Task 17: 前端构建验证

**Files:**
- All modified in `src/teacher_portal/frontend` and `src/user_portal/frontend`

**Interfaces:**
- Consumes: 所有前端改动
- Produces: TypeScript 类型检查通过，构建成功

- [ ] **Step 1: 教师 Portal 类型检查**

Run: `cd src/teacher_portal/frontend && npm run build`
Expected: Build succeeded.

- [ ] **Step 2: 学生 Portal 类型检查**

Run: `cd src/user_portal/frontend && npm run build`
Expected: Build succeeded.

- [ ] **Step 3: Commit（如修复了类型问题）**

```bash
git add -A
git commit -m "fix(portals): resolve frontend type/build issues"
```

---

### Task 18: 端到端手动验证

**Files:**
- 无代码修改

**Interfaces:**
- Consumes: 完整前后端
- Produces: 功能验证通过

- [ ] **Step 1: 启动基础设施**

Run: `./script/env-script/01-postgres/start.sh`

- [ ] **Step 2: 启动 Homework 服务**

Run: `cd src/services/ruoyu.homework && dotnet run --project src/Host/Ruoyu.Study.Homework.Host.csproj`

- [ ] **Step 3: 启动 Teacher Portal 和 User Portal**

Run:
```bash
cd src/teacher_portal/backend && dotnet run --project TeacherWebApi/TeacherWebApi.csproj
cd src/user_portal/backend && dotnet run --project WebApi/WebApi.csproj
```

Run in separate terminals:
```bash
cd src/teacher_portal/frontend && npm run dev
cd src/user_portal/frontend && npm run dev
```

- [ ] **Step 4: 执行验证清单**

1. 教师登录 → 作业本 → 新建任务 → 选"打卡任务" → 选学生/学科/标题/开始日期/连续 N 天 → 创建成功
2. 学生登录 → 作业列表 → 打开该打卡任务 → 看到日历
3. 学生点击"今日签到" → 拍照/选多张图 → 提交成功
4. 日历中今天显示"已提交"，图例只剩"已提交/未提交"
5. 教师打开"查看进度" → 看到该学生完成天数和完成率，无总分列
6. 尝试点击过去/未来日期，无法签到

- [ ] **Step 5: 记录验证结果**

在计划末尾或单独测试记录中勾选以上验证项。

---

## 文档更新

- [ ] 更新 `src/services/ruoyu.homework/docs/modules/Homework/02-SPEC.md`
  - 移除 review 端点
  - 更新创建请求/响应 DTO
  - 更新日历/进度响应字段
  - 更新错误码表

- [ ] 更新 `src/services/ruoyu.homework/docs/modules/Homework/03-DESIGN.md`
  - 移除评分引擎章节
  - 更新数据模型描述
  - 更新数据流图

- [ ] 更新 `src/services/ruoyu.homework/docs/database/tables/homework.md`
  - 移除 `window_days`/`scoring_model`/`period_mode`

- [ ] 更新 `src/services/ruoyu.homework/docs/database/tables/homework_daily_submission.md`
  - 移除 `score`/`penalty`/`reviewed_by`/`reviewed_at`

- [ ] 更新 `PROJECT.md`（如结构无变化则无需更新）

---

## Self-Review Checklist

- [ ] Spec coverage: 每个设计章节都有对应任务实现
- [ ] Placeholder scan: 计划中无 "TBD"/"TODO"/"implement later"
- [ ] Type consistency: 后端 `HomeworkDomainService` 签名与端点 DTO 一致；前端 `CalendarDay` / `StudentProgress` 类型与后端响应一致
- [ ] File paths: 所有路径精确到文件
- [ ] Testability: 每个后端任务结束都有编译/测试命令；前端任务结束都有构建命令
