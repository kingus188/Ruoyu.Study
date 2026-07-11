# Homework 模块 — 任务清单 (TASKS)

> **协议策略（ADR-003）**：Homework 目标态 WebAPI-Only。Normal 作业 9 个 gRPC RPC 全部迁移为 HTTP；新建 NormalHttpEndpoints（9 个 HTTP 端点）；gRPC HomeworkServiceImpl 迁移窗口期保留不动、不扩。

## 任务拆解

### Phase 1：Schema + 文档（已完成）

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| HW-01 | 文档：homework.md + homework_daily_submission.md + design + tasks | completed | docs/ |
| HW-01b | 补全文档：01-FEATURE + 02-SPEC + 05-TESTS + 06-CONVENTIONS（HTTP 全量 API）| completed | docs/ |
| HW-01c | 更新 ADR-003: target-state 升级"全部 WebAPI" + 端点映射表 | pending | docs/overview/ADR-003-*.md |

### Phase 2：Normal HTTP 9 端点迁移（核心任务）

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| HW-02 | Schema：HomeworkEntity +7 列（teacher_id / homework_type / period_* / scoring_model）| pending | HomeworkEntity.cs |
| HW-03 | Schema：HomeworkDailySubmissionEntity 新建 | pending | HomeworkDailySubmissionEntity.cs |
| HW-04 | Schema：HomeworkDbContext + DbSet + entity config | pending | HomeworkDbContext.cs |
| HW-05 | Schema：DatabaseInitializer（daily_submission DDL + homework ALTER）| pending | DatabaseInitializer.cs |
| HW-06 | Domain Models：HomeworkModel +7 属性 | pending | HomeworkModel.cs |
| HW-07 | Domain Models：HomeworkDailySubmissionModel + 枚举 | pending | HomeworkDailySubmissionModel.cs |
| HW-08 | Domain Repos：IHomeworkDailySubmissionRepository + 实现 | pending | IHomeworkDailySubmissionRepository.cs |
| HW-09 | Domain Repos：新增 IHomeworkRepository 方法（GetList 过滤 / GetHistory）| pending | IHomeworkRepository.cs |
| HW-10 | Domain Service：CreateHomeworkAsync + GetHomeworkAsync + GetHomeworkListAsync | pending | HomeworkDomainService.cs |
| HW-11 | Domain Service：UpdateHomeworkAsync + DeleteHomeworkAsync | pending | HomeworkDomainService.cs |
| HW-12 | Domain Service：SubmitHomeworkAsync + ReviewHomeworkAsync | pending | HomeworkDomainService.cs |
| HW-13 | Domain Service：LogProcessAsync + GetProcessHistoryAsync | pending | HomeworkDomainService.cs |
| HW-14 | Domain Service：9 个 Normal HTTP 方法的参数校验 + 错误码映射 | pending | HomeworkDomainService.cs |
| HW-15 | HTTP 端点：NormalHttpEndpoints.cs（Create/Get/List/Update/Delete/Submit/Review/LogProcess/GetHistory）| pending | NormalHttpEndpoints.cs |
| HW-16 | Domain Service：PeriodicCheckIn 5 个方法（CreatePeriodicTaskAsync / DailySubmitAsync / GetCalendarAsync / GetStudentsProgressAsync / ReviewPeriodicAsync）| pending | HomeworkDomainService.cs |
| HW-17 | Domain Service：评分引擎 CalculateScore（internal static）| pending | HomeworkDomainService.cs |
| HW-18 | HTTP 端点：PeriodicCheckInEndpoints.cs（5 个 HTTP 端点）| pending | PeriodicCheckInEndpoints.cs |
| HW-19 | DI 注册 + Program.cs（MapNormalHttpEndpoints + MapPeriodicCheckInEndpoints，gRPC 注册保留 deprecated）| pending | Program.cs |
| HW-20 | UT：评分引擎 CalculateScore | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-21 | UT：DailySubmit 幂等 | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-22 | UT：日历视图聚合 | pending | PeriodicCheckInDomainServiceTests.cs |
| HW-23 | UT：Normal 9 个 Domain Service 方法 | pending | HomeworkDomainServiceTests.cs |
| HW-24 | UT：Normal 9 个 HTTP 端点（参数校验 + 错误码）| pending | HomeworkDomainServiceTests.cs |
| HW-25 | 编译验证 + dotnet test | pending | — |

## 依赖图

```
HW-02..09 (schema + models + repos)
  → HW-10..14 (Normal domain service 9 方法)
  → HW-15     (NormalHttpEndpoints 9 端点)
  → HW-16..17 (PeriodicCheckIn 5 方法 + 评分引擎)
  → HW-18     (PeriodicCheckInEndpoints 5 端点)
  → HW-19     (DI + Program.cs)
  → HW-20..24 (UT: 评分引擎 + 幂等 + 日历 + Normal 9 + HTTP 9)
  → HW-25     (verify: dotnet build + dotnet test)

注: HW-01c 可与 HW-02..25 并行。
```

## 命令速查

```bash
# 构建
dotnet build src/services/ruoyu.homework/Ruoyu.Study.Homework.sln --configuration Release

# 全部测试
dotnet test src/services/ruoyu.homework/src/Tests --configuration Release

# 仅 Normal 测试
dotnet test src/services/ruoyu.homework/src/Tests --configuration Release \
  --filter "FullyQualifiedName~HomeworkDomainServiceTests"

# 仅 PeriodicCheckIn 测试
dotnet test src/services/ruoyu.homework/src/Tests --configuration Release \
  --filter "FullyQualifiedName~PeriodicCheckIn"
```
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
