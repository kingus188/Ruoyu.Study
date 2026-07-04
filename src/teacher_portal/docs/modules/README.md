# 功能索引

| 业务域 | 功能点入口 |
|--------|------------|
| Admin | [IdentityUserManagement](./Admin/IdentityUserManagement/01-FEATURE.md), [SubjectManagement](./Admin/SubjectManagement/01-FEATURE.md), [TeacherManagement](./Admin/TeacherManagement/01-FEATURE.md) |
| Auth | [CheckTeacher](./Auth/CheckTeacher/01-FEATURE.md), [GetCurrentUser](./Auth/GetCurrentUser/01-FEATURE.md), [IdentityCallback](./Auth/IdentityCallback/01-FEATURE.md), [SmsLogin](./Auth/SmsLogin/01-FEATURE.md), [SsoLogin](./Auth/SsoLogin/01-FEATURE.md) |
| EnumOptions | [EnumOptions](./EnumOptions/EnumOptions/01-FEATURE.md) |
| Image | [ImageProxy](./Image/ImageProxy/01-FEATURE.md) |
| Mistake | [Mistake 模块（教师侧）](./Mistake/README.md) — 引用 `MistakeReviewBff.Shared` 共享库（端点清单/DTO/UT 策略见 [common 共享库文档](../../../../services/ruoyu.common/docs/bff-shared/README.md)），仅记录教师侧特有逻辑（TeacherSubjectResolver 查 teacher_subjects 表） |
| MistakeReview | [AddMistakeItem](./MistakeReview/AddMistakeItem/01-FEATURE.md), [CompleteReview](./MistakeReview/CompleteReview/01-FEATURE.md), [MistakeList](./MistakeReview/MistakeList/01-FEATURE.md), [PendingReview](./MistakeReview/PendingReview/01-FEATURE.md), [ReturnMistake](./MistakeReview/ReturnMistake/01-FEATURE.md), [ReviewAction](./MistakeReview/ReviewAction/01-FEATURE.md), [ReviewDetail](./MistakeReview/ReviewDetail/01-FEATURE.md) |
| Student | [SetDefaultStudent](./Student/SetDefaultStudent/01-FEATURE.md) |

> 共享逻辑（错题审核 11 端点、DTO、ISubjectResolver 接口、UT 策略）单一事实源在 [ruoyu.common BFF 共享库文档](../../../../services/ruoyu.common/docs/bff-shared/README.md)。
