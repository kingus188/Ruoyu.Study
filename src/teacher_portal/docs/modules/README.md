# 功能索引

> **共享库文档引用**
>
> 以下端点的端点清单、DTO、设计、UT 策略由共享库提供，单一事实源位于 [common BFF 共享库文档](../../../../services/ruoyu.common/docs/bff-shared/README.md)：
> - 错题审核 11 端点 `/api/mistake/*` → [MistakeReviewBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)
> - 图片代理 `GET /api/image` → [MistakeUploadBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md)（含 GetImage 端点）
> - SSO / Callback / CheckTeacher 端点 → [PortalAuthBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)（PortalSsoControllerBase）
> - SendSmsCode / SmsLogin 内的 Identity 调用、学生列表拉取 → [PortalAuthBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 设置默认学生 `POST /api/student/set-default` → [PortalAuthBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)
> - 枚举选项 `GET /api/enum-options` → [PortalAuthBff.Shared](../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)

| 业务域 | 功能点入口 | 说明 |
|--------|------------|------|
| Admin | [IdentityUserManagement](./Admin/IdentityUserManagement/01-FEATURE.md), [SubjectManagement](./Admin/SubjectManagement/01-FEATURE.md), [TeacherManagement](./Admin/TeacherManagement/01-FEATURE.md) | teacher_portal 独有业务 |
| Auth | [GetCurrentUser](./Auth/GetCurrentUser/01-FEATURE.md), [SmsLogin](./Auth/SmsLogin/01-FEATURE.md) | teacher_portal 子类特有（DB 角色校验、TeacherDbService 调用） |
| Mistake | [Mistake 模块（教师侧）](./Mistake/README.md) | 教师侧特有逻辑（TeacherSubjectResolver 查 teacher_subjects 表） |
| MistakeReview | [AddMistakeItem](./MistakeReview/AddMistakeItem/01-FEATURE.md), [CompleteReview](./MistakeReview/CompleteReview/01-FEATURE.md), [MistakeList](./MistakeReview/MistakeList/01-FEATURE.md), [PendingReview](./MistakeReview/PendingReview/01-FEATURE.md), [ReturnMistake](./MistakeReview/ReturnMistake/01-FEATURE.md), [ReviewAction](./MistakeReview/ReviewAction/01-FEATURE.md), [ReviewDetail](./MistakeReview/ReviewDetail/01-FEATURE.md) | 教师侧 UI 交互（科目筛选、AI 根因刷新等） |
| Homework | [Homework 模块](./H/01-FEATURE.md) | 教师给学生指派通用作业 / 打卡任务（新建任务 modal + 进度查看，复用 useAuth.apiFetch 直调 homework 服务 HTTP API）|
