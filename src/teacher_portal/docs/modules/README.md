# 功能索引

- [Paper-based mistake re-practice](../../../../docs/integrations/mistake-repractice/spec.md) covers teacher selection, assignment, shared review and correction. See the [cross-portal design](../../../../docs/integrations/mistake-repractice/design.md).

- [Learning analysis archive](../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md) covers report revisions, material access and exercise publication.

> **共享库文档引用**
>
> 以下端点的端点清单、DTO、设计、UT 策略由共享库提供，单一事实源位于 [common BFF 共享库文档](../../../ruoyu.common/docs/bff-shared/README.md)：
> - Confirmed mistakes and [exam archive](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive) → [MistakeReviewBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)
> - 图片代理 `GET /api/image` → [MistakeUploadBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)（含 GetImage 端点）
> - SSO / Callback / CheckTeacher 端点 → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)（PortalSsoControllerBase）
> - SendSmsCode / SmsLogin / PasswordLogin 内的 Identity 调用、学生列表拉取 → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 设置默认学生 `POST /api/student/set-default` → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 枚举选项 `GET /api/enum-options` → [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)

| 业务域 | 功能点入口 | 说明 |
|--------|------------|------|
| Auth | [GetCurrentUser](./Auth/GetCurrentUser/01-FEATURE.md), [教师登录](./Auth/Login.md) | teacher_portal 子类特有（DB 角色校验、TeacherDbService 调用） |
| Mistake | [Mistake 模块（教师侧）](./Mistake/README.md) | 教师侧特有逻辑（TeacherSubjectResolver 查 teacher_subjects 表） |
| MistakeReview | [MistakeList](./MistakeReview/MistakeList/01-FEATURE.md) | 教师侧错题查看能力 |
| Homework | [Homework 模块](./H/Homework.md), [一次性作业查询与批阅](./H/NormalHomeworkReview.md) | 教师给学生指派通用作业 / 打卡任务并查看、批阅提交 |
| Daily | [教师日常：全班看板](./DailyRoster.md) | 全部管辖学生的背单词与听课文名单、提醒、卡片内打卡月历与学生抽屉 (学习计划 and 学习情况) |
| Nudge | [Student reminders (催一下)](./StudentNudge.md) | Reminder text with a direct link, sent from the teacher's own WeChat or Messages; roster rows, pending homework and check-ins. No backend call |
| Listening | [Listening calendar](./ListeningCalendar.md) — selected student daily listening and per-pass details |
| AdminConsole | [Administration console](./AdminConsole.md) | SignaCore-administrator console at `/teacher/console/` (ADR-0030): teachers, mistake items and sign-in lines. It replaced the `/api/admin/*` teacher-management endpoints that only Ruoyu.Admin called |
| Vocabulary | [背单词计划 BFF](./Vocabulary/TeacherVocabularyPlans.md), [学生易错词](./Vocabulary/TeacherVocabularyErrorProne.md), [mastered and due words](./Vocabulary/TeacherVocabularyWords.md), [学生生词本](./Vocabulary/TeacherVocabularyNotebook.md) | 教师创建、调整与交还持续学习设置管理权；学习记录由 Student 主责 |
