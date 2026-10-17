# Homework 模块 — 设计说明 (DESIGN)

## 设计决策

### 多态 homework_type

`homework` 表通过 `homework_type` discriminator 区分 Normal / PeriodicCheckIn / PrintThenSubmit(reserved) 三种类型。

- **Normal**：原有一次性作业链路，子存储在 `homework_detail`，状态机 Pending→Submitted→Reviewed 不变。
- **PeriodicCheckIn**：周期性打卡，子存储在 `homework_daily_submission`，每天一行，仅记录 submitted/absent 并统计完成率。
- **PrintThenSubmit**：预留，当前不实施。

### 为什么不建独立打卡服务

ADR-002 决策：打卡是 homework 的扩展类型，复用现有 homework 服务基础设施（DB 上下文、仓储模式、HTTP 端点），避免跨服务分布式事务。

> 协议约束（ADR-003）：homework 目标态为 **WebAPI-Only**。全部 13 个 API 端点通过 HTTP 暴露（Normal 9 + PeriodicCheckIn 4），gRPC 主机已于 2026-07-12 下线。

### 为什么 PeriodicCheckIn 不用 homework_detail

- `homework_detail` 是 1:1 关系（一次汇总），打卡需要每天一行粒度。
- `homework_daily_submission` 是 1:N 关系（N 天 N 行），含 UNIQUE(homework_id, student_id, sub_date) 保证幂等。
- 两种类型数据模型根本不同，拆表更清晰。

### 打卡统计

简化后的 PeriodicCheckIn 不再计算分数，仅以完成率衡量进度：

```
completion_rate = actual_days / period_days
```

- `actual_days`：该学生 `status = 'submitted'` 的 distinct `sub_date` 数量。历史重复 homework 行按可解析的 Student GUID 合并，同一天跨重复行只计算一次，完成率上限为 1。
- 教师端按任务批次聚合全部学生的进度。新数据按稳定 `batch_id` 聚合；旧数据（`batch_id` 为 NULL）退化为 `(teacher_id, title, subject, start_date, period_days)` 兼容聚合，**subject 必须参与聚合签名**，避免不同学科的旧任务被错误合并。
- 不补交：学生只能提交今天（按本地时区 23:59 前算当天）的打卡。

### 任务批次标识（batch_id）

一次教师指派 = 一个任务批次。`CreatePeriodicTaskAsync` 每次请求生成一个稳定的 `batch_id`（UUID），同一请求创建的所有学生 homework 行共享该 `batch_id`。

- **每名学生一行**：Teacher BFF 使用 Student 服务 canonical ID，按大小写不敏感语义稳定去重；Domain 对所有调用再次过滤空白并去重。
- **新数据**：`batch_id` 非空，教师列表和学生进度查询按 `batch_id` 精确聚合。
- **旧数据兼容**：`batch_id` 为 NULL 的历史行按 `(teacher_id, title, subject, start_date, period_days)` 签名聚合，避免不同学科混在一起，且不得静默丢失旧任务。
- **教师列表**：按任务批次分页和计数（`totalCount` 按批次数，不是 homework 学生行数）；`studentCount` 按大小写不敏感的 distinct student ID 计算。每个批次摘要至少返回 `batchId`、`representativeHomeworkId`、`title`、`subject`、`startDate`、`periodDays`、`createdAt`、`studentCount`、`homeworkType`。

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
│   │   ├── NormalHttpEndpoints.cs                    # Normal 9 个 HTTP 端点（gRPC 已下线）
│   │   ├── PeriodicCheckInEndpoints.cs               # PeriodicCheckIn 5 个 HTTP 端点
│   │   └── HomeworkHttpResponse.cs                   # 统一响应信封 helper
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
    List<string> studentIds, Guid teacherId, int subject,
    string? title, int periodDays, DateOnly startDate);

// 获取学生日历视图
Task<CalendarViewModel> GetCalendarAsync(Guid homeworkId, Guid studentId);

// 每日提交（幂等 upsert，仅当天可提交）
Task<HomeworkDailySubmissionModel> DailySubmitAsync(
    Guid homeworkId, Guid studentId, DateOnly subDate,
    List<string> imagePaths, int timezoneOffsetMinutes);

// 获取批次全部学生进度；teacherId 参数仅兼容旧内部调用，不再校验任务创建者
Task<List<StudentProgressModel>> GetStudentsProgressAsync(Guid homeworkId, Guid teacherId);

// 教师端读取一个经 BFF 校验的管辖学生进度；任务创建教师不参与读取授权
Task<List<StudentProgressModel>> GetStudentProgressAsync(Guid homeworkId, Guid studentId);

// 教师查看单个学生的打卡日历（含每日 imagePaths）
// homeworkId 传批次的 representativeHomeworkId，服务端在批次内定位 studentId 自己那行
Task<CalendarViewModel> GetStudentCalendarForTeacherAsync(
    Guid homeworkId, Guid studentId);

// 获取当前教师打卡任务列表（teacherId 由 BFF 注入）
Task<(List<Guid> ItemIds, int TotalCount)> GetTeacherPeriodicTasksAsync(
    Guid teacherId, int subject, int page, int size);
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
            period_days, start_date, teacher_id,
            status = Pending
          }
      → _homeworkRepository.AddAsync (batch)
      → _unitOfWork.SaveChangesAsync()
  → return { homework_ids: [...] }
```

### 每日提交

```
POST /api/student/homework/{id}/daily-submit
  → PeriodicCheckInEndpoints.DailySubmit
  → HomeworkDomainService.DailySubmitAsync(homeworkId, studentId, subDate, imagePaths, timezoneOffsetMinutes)
      → 查找 homework (验证 PeriodicCheckIn 类型 + 属于该学生)
      → 校验 subDate 在 [start_date, start_date + period_days - 1] 范围内
      → 校验 subDate 等于用户本地时区的今天（`timezoneOffsetMinutes` 为 UTC→本地偏移，东时区为正）
      → 查找已有 submission: repo.GetAsync(homeworkId, studentId, subDate)
      → if exists: update image_paths + submitted_at
      → else: create new submission with status = submitted
      → _unitOfWork.SaveChangesAsync()
```

读取提交行之前的完整校验顺序（含图片路径规则）见 [周期性打卡提交](./PeriodicCheckInSubmission.md)。

### 教师查看单个学生的打卡照片

教师侧列表拿到的是批次的 `representativeHomeworkId`，而 PeriodicCheckIn 每名学生一行 homework，
因此不能把这个 ID 直接当成目标学生的作业行。

```
GET /api/admin/homework/{id}/student-calendar?teacherId=&studentId=
  → PeriodicCheckInEndpoints.GetStudentCalendarForTeacher（校验两个 ID 非空 GUID）
  → HomeworkDomainService.GetStudentCalendarForTeacherAsync(homeworkId, teacherId, studentId)
      → 查找 homework（验证 PeriodicCheckIn 类型 + teacher_id == teacherId）
      → repo.GetSiblingsByBatchAsync(homework) 取批次内全部学生行
      → 在批次内按 GUID 语义（大小写不敏感）定位 studentId 自己那行
          → 找不到 → HOMEWORK_NOT_FOUND
          → 该行 teacher_id != teacherId → HOMEWORK_TASK_NOT_OWNED
      → BuildCalendarAsync(studentHomework, studentId)  ← 与学生端日历共用
```

- 第二次归属校验针对 legacy 行：`batch_id` 为 NULL 时按任务配置签名聚合，签名碰撞不得让教师读到他人学生的图片。
- 日历构建逻辑（窗口展开 + `ImagePaths` 拷贝）由 `BuildCalendarAsync` 与学生端 `GetCalendarAsync` 共用，保证两端看到的窗口形状和图片集合一致。
- 教师视角只读：本端点不提供任何打卡写操作。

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
  → Teacher Portal BFF 读取任务并按 studentId 校验当前教师管辖关系
  → BFF 从 JWT 注入 reviewerId（任务创建教师不参与批阅授权）
  → NormalHttpEndpoints.ReviewAsync
  → HomeworkDomainService.ReviewHomeworkAsync(homeworkId, reviewerId, comments, gradeValue)
      → 按 homework.grading_type 校验 gradeValue（正确率 / 分数 / 仅评语）
      → 更新 detail.review_comments + grade_value + reviewed_by + reviewed_at
      → 首次批阅或再次修改均令 homework.status = Reviewed
      → process_log(Reviewed，记录评分方案、修改教师及数值变化)
  → return { success }
```

### 教师操作授权

Teacher Portal BFF 对 Normal 详情、更新、删除、批阅、流程历史、批注保存和批注原图使用同一授权规则：先读取任务取得 `studentId`，再通过 Student 服务确认当前教师管辖该学生。通过后所有教师权限一致；任务 `teacherId` 仅为创建审计信息，不参与授权。Homework 服务信任 BFF 注入的实际操作教师，并在 `reviewed_by`、批注 `updated_by` 等字段记录实际操作者。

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
| DailySubmit 非 PeriodicCheckIn 类型 | 400 | HOMEWORK_NOT_PERIODIC |
| DailySubmit 日期不在任务窗口内 | 400 | HOMEWORK_OUT_OF_RANGE |
| DailySubmit 日期不是今天 | 400 | HOMEWORK_NOT_TODAY |
| DailySubmit 非 homework 所属学生 | 403 | HOMEWORK_NOT_OWNER |
| 日历/进度查询 homework 不存在 | 404 | HOMEWORK_NOT_FOUND |
