# Homework 模块 — 设计说明 (DESIGN)

## 设计决策

### 多态 homework_type

`homework` 表通过 `homework_type` discriminator 区分 Normal / PeriodicCheckIn / PrintThenSubmit(reserved) 三种类型。

- **Normal**：原有一次性作业链路，子存储在 `homework_detail`，状态机 Pending→Submitted→Reviewed 不变。
- **PeriodicCheckIn**：周期性打卡，子存储在 `homework_daily_submission`，每天一行，评分引擎独立计算。
- **PrintThenSubmit**：预留，当前不实施。

### 为什么不建独立打卡服务

ADR-002 决策：打卡是 homework 的扩展类型，复用现有 homework 服务基础设施（DB 上下文、仓储模式、HTTP 端点），避免跨服务分布式事务。

> 协议约束（ADR-003）：homework 目标态为 **WebAPI-Only**。新 API 一律走 HTTP，禁止新增 gRPC 端点。现有 gRPC 主机（9 个存量 RPC）处于 deprecation / 迁移窗口期，按单独 task 迁移。

### 为什么 PeriodicCheckIn 不用 homework_detail

- `homework_detail` 是 1:1 关系（一次汇总），打卡需要每天一行粒度。
- `homework_daily_submission` 是 1:N 关系（N 天 N 行），含 UNIQUE(homework_id, student_id, sub_date) 保证幂等。
- 两种类型数据模型根本不同，拆表更清晰。

### 评分引擎设计

`scoring_model = completion_rate`（默认）：

```
final_score = (actual_days / period_days) × 60
            + avg(daily_score) × 30
            - SUM(penalty)
            + (actual_days == period_days AND all_on_time ? +5 : 0)
```

- 评分计算在 `HomeworkDomainService` 中实现，输入为 `homework` 行 + 该学生所有 `homework_daily_submission` 行。
- `scoring_model` 字段预留扩展：`daily_avg` / `manual` 未来可加。
- 教师可在 Review 时手动覆盖 final_score。

### DailySubmit 幂等

- DB 层：`UNIQUE(homework_id, student_id, sub_date)` 约束。
- 应用层：先查询是否存在，存在则 UPDATE（覆盖 image_paths 和 submitted_at），不存在则 INSERT。
- EF Core `Upsert` 模式：先尝试 FindAsync，null 则 Add，否则 Update。

### 师生关系

不建新关系表。依赖 teacher_portal BFF 的 `IStudentInfoFetcher` 读取教师管辖学生列表。homework 行挂 `teacher_id`。

## 目录与文件结构

```
src/services/ruoyu.homework/
├── src/
│   ├── Database/
│   │   ├── Entities/
│   │   │   ├── HomeworkEntity.cs                    # +7 列
│   │   │   ├── HomeworkDetailEntity.cs              # 不动
│   │   │   ├── HomeworkProcessLogEntity.cs          # 不动
│   │   │   └── HomeworkDailySubmissionEntity.cs     # 新建
│   │   ├── Repositories/
│   │   │   ├── HomeworkRepository.cs                # 不动
│   │   │   ├── HomeworkDetailRepository.cs          # 不动
│   │   │   ├── HomeworkProcessLogRepository.cs      # 不动
│   │   │   ├── HomeworkDailySubmissionRepository.cs # 新建
│   │   │   └── UnitOfWork.cs                        # 不动
│   │   ├── HomeworkDbContext.cs                      # +DbSet + entity config
│   │   └── DatabaseInitializer.cs                    # +daily_submission DDL + homework ALTER
│   ├── Domain/
│   │   ├── Models/
│   │   │   ├── HomeworkModel.cs                      # +7 属性
│   │   │   └── HomeworkDailySubmissionModel.cs       # 新建
│   │   ├── Repositories/
│   │   │   ├── IHomeworkRepository.cs                # 不动
│   │   │   ├── IHomeworkDetailRepository.cs          # 不动
│   │   │   ├── IHomeworkProcessLogRepository.cs      # 不动
│   │   │   └── IHomeworkDailySubmissionRepository.cs # 新建
│   │   └── Services/
│   │       └── HomeworkDomainService.cs              # +PeriodicCheckIn 分支
│   ├── Service/
│   │   ├── HomeworkServiceImpl.cs                    # deprecated（gRPC 存量 9 RPC，迁移窗口期不动、不扩）
│   │   ├── NormalHttpEndpoints.cs                    # 新建（9 个 HTTP 端点 = 9 个 gRPC RPC 迁移）
│   │   └── PeriodicCheckInEndpoints.cs               # 新建（5 个 HTTP 端点）
│   └── Host/
│       ├── Program.cs                                # +DI + MapNormalHttpEndpoints + MapPeriodicCheckInEndpoints
│       └── appsettings.json                          # 不动
└── src/Tests/
    └── Ruoyu.Study.Homework.Domain.Tests/
        ├── HomeworkDomainServiceTests.cs             # +Normal HTTP 9 个方法测试
        ├── HomeworkDomainServiceAdditionalTests.cs   # 不动
        └── PeriodicCheckInDomainServiceTests.cs      # 新建
```

## 关键接口签名

### IHomeworkDailySubmissionRepository

```csharp
public interface IHomeworkDailySubmissionRepository
{
    Task<HomeworkDailySubmissionModel?> GetAsync(Guid homeworkId, Guid studentId, DateOnly subDate);
    Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAndStudentAsync(Guid homeworkId, Guid studentId);
    Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAsync(Guid homeworkId);
    Task AddAsync(HomeworkDailySubmissionModel model);
    Task UpdateAsync(HomeworkDailySubmissionModel model);
}
```

### HomeworkDomainService 新增方法

```csharp
// 创建周期性打卡任务（每个学生一条 homework 行）
Task<List<Guid>> CreatePeriodicTaskAsync(
    List<string> studentIds, Guid teacherId, int subject, int grade,
    string? title, string periodMode, int periodDays, int windowDays,
    DateOnly startDate, string scoringModel = "completion_rate");

// 获取学生日历视图
Task<CalendarViewModel> GetCalendarAsync(Guid homeworkId, Guid studentId);

// 每日提交（幂等 upsert）
Task<HomeworkDailySubmissionModel> DailySubmitAsync(
    Guid homeworkId, Guid studentId, DateOnly subDate, List<string> imagePaths);

// 获取所有学生进度
Task<List<StudentProgressModel>> GetStudentsProgressAsync(Guid homeworkId);

// 教师评审
Task<bool> ReviewPeriodicAsync(
    Guid homeworkId, Guid studentId, string reviewerId,
    List<DailyScoreInput> dailyScores, string? overallComment);
```

### 评分引擎

```csharp
// internal 可测试
internal static ScoringResult CalculateScore(
    int periodDays, int actualDays, List<double> dailyScores,
    double totalPenalty, bool allOnTime);
```

## 数据流

### 创建周期性打卡

```
POST /api/admin/homework/periodic
  → PeriodicCheckInEndpoints.CreatePeriodicTask
  → HomeworkDomainService.CreatePeriodicTaskAsync(studentIds, teacherId, ...)
      → foreach studentId:
          new HomeworkEntity {
            homework_type = "PeriodicCheckIn",
            period_mode, period_days, window_days,
            start_date, scoring_model, teacher_id,
            status = Pending
          }
      → _homeworkRepository.AddAsync (batch)
      → _unitOfWork.SaveChangesAsync()
  → return [{ homeworkId }]
```

### 每日提交

```
POST /api/student/homework/{id}/daily-submit
  → PeriodicCheckInEndpoints.DailySubmit
  → HomeworkDomainService.DailySubmitAsync(homeworkId, studentId, date, imagePaths)
      → 查找 homework (验证 PeriodicCheckIn 类型 + 属于该学生)
      → 查找已有 submission: repo.GetAsync(homeworkId, studentId, date)
      → if exists: update image_paths + submitted_at
      → else: create new submission
          → 检查是否超期 → status = late, penalty = 0.5
      → _unitOfWork.SaveChangesAsync()
```

### 教师评审

```
POST /api/admin/homework/{id}/review/{studentId}
  → PeriodicCheckInEndpoints.ReviewPeriodic
  → HomeworkDomainService.ReviewPeriodicAsync(...)
      → 获取该学生所有 submissions
      → 更新 daily score + reviewed_by + reviewed_at
      → CalculateScore(...)
      → 更新 homework.status = Reviewed
      → _unitOfWork.SaveChangesAsync()
```

## Normal HTTP 数据流

### 创建作业

```
POST /api/homework
  → NormalHttpEndpoints.CreateAsync
  → HomeworkDomainService.CreateHomeworkAsync(studentId, subject, grade, title, images, comments, deadline)
      → new HomeworkEntity { homework_type = "Normal", status = Pending }
      → _homeworkRepository.AddAsync
      → 写入 homework_detail（如有 images/comments）
      → 写入 homework_process_log(action = Created)
      → _unitOfWork.SaveChangesAsync()
  → return { homeworkId }
```

### 提交作业

```
POST /api/homework/{id}/submit
  → NormalHttpEndpoints.SubmitAsync
  → HomeworkDomainService.SubmitHomeworkAsync(homeworkId, studentId, imagePaths, comments)
      → 验证 homework 存在 + 类型=Normal + 学生匹配
      → 更新 homework_detail(image_paths, comments)
      → homework.status = Submitted
      → process_log(Submitted)
  → return { success }
```

### 批阅作业

```
POST /api/homework/{id}/review
  → NormalHttpEndpoints.ReviewAsync
  → HomeworkDomainService.ReviewHomeworkAsync(homeworkId, reviewerId, comments, score)
      → 更新 detail.review_comments + score
      → homework.status = Reviewed
      → process_log(Reviewed)
  → return { success }
```

### 查询 / 列表 / 更新 / 删除 / 流程日志

```
GET  /api/homework/{id}              → 查询单条（含 detail）
GET  /api/homework?subject=&grade=   → 列表（按身份过滤：学生只看自己，教师看自己的 students）
PUT  /api/homework/{id}              → 可选字段更新（title/subject/comments/deadline）
DELETE /api/homework/{id}            → 软删? 硬删 todo
POST /api/homework/{id}/process-log  → 写流程日志
GET  /api/homework/{id}/process-history → 返回日志时间线
```

## 错误处理

| 场景 | HTTP | 说明 |
|------|------|------|
| 创建时 studentIds 为空 | 400 | HOMEWORK_STUDENT_IDS_REQUIRED |
| periodDays <= 0 | 400 | HOMEWORK_INVALID_PERIOD_DAYS |
| windowDays < periodDays | 400 | HOMEWORK_INVALID_WINDOW_DAYS |
| DailySubmit 非 PeriodicCheckIn 类型 | 400 | HOMEWORK_NOT_PERIODIC |
| DailySubmit 非 homework 所属学生 | 403 | HOMEWORK_NOT_OWNER |
| 日历/进度查询 homework 不存在 | 404 | HOMEWORK_NOT_FOUND |
