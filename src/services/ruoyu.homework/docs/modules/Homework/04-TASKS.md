# Homework 模块 — 任务清单 (TASKS)

## 任务拆解

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| HW-01 | 文档：homework.md + homework_daily_submission.md + design + tasks | completed | docs/ |
| HW-02 | Schema：HomeworkEntity +7 列 | pending | HomeworkEntity.cs |
| HW-03 | Schema：HomeworkDailySubmissionEntity 新建 | pending | HomeworkDailySubmissionEntity.cs |
| HW-04 | Schema：HomeworkDbContext + DbSet + entity config | pending | HomeworkDbContext.cs |
| HW-05 | Schema：DatabaseInitializer + daily_submission DDL + homework ALTER | pending | DatabaseInitializer.cs |
| HW-06 | Domain Models：HomeworkModel +7 属性 | pending | HomeworkModel.cs |
| HW-07 | Domain Models：HomeworkDailySubmissionModel + 枚举 | pending | HomeworkDailySubmissionModel.cs |
| HW-08 | Domain Repos：IHomeworkDailySubmissionRepository + 实现 | pending | IHomeworkDailySubmissionRepository.cs |
| HW-09 | Domain Service：CreatePeriodicTaskAsync | pending | HomeworkDomainService.cs |
| HW-10 | Domain Service：DailySubmitAsync (幂等 upsert) | pending | HomeworkDomainService.cs |
| HW-11 | Domain Service：GetCalendarAsync | pending | HomeworkDomainService.cs |
| HW-12 | Domain Service：GetStudentsProgressAsync | pending | HomeworkDomainService.cs |
| HW-13 | Domain Service：ReviewPeriodicAsync + 评分引擎 | pending | HomeworkDomainService.cs |
| HW-14 | API 端点：5 个 HTTP 端点 | pending | PeriodicCheckInEndpoints.cs |
| HW-15 | DI 注册 + Program.cs | pending | Program.cs |
| HW-16 | UT：评分引擎 | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-17 | UT：DailySubmit 幂等 | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-18 | UT：日历视图聚合 | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-19 | 编译验证 + dotnet test | pending | — |

## 依赖图

```
HW-02..08 (schema + models + repos) → HW-09..13 (domain service) → HW-14..15 (endpoints + DI) → HW-16..19 (tests + verify)
```

## 命令速查

```bash
# 构建
dotnet build src/services/ruoyu.homework/Ruoyu.Study.Homework.sln --configuration Release

# 运行全部测试
dotnet test src/services/ruoyu.homework/src/Tests --configuration Release

# 仅运行 PeriodicCheckIn 测试
dotnet test src/services/ruoyu.homework/src/Tests --configuration Release \
  --filter "FullyQualifiedName~PeriodicCheckIn"
```
