# 功能域索引

## 业务域清单

| 域 | 说明 | 功能点 |
|----|------|--------|
| Auth | 认证与身份 | SmsLogin, SsoLogin, IdentityCallback, CheckTeacher, GetCurrentUser |
| Admin | 管理员操作 | TeacherManagement, SubjectManagement, IdentityUserManagement |
| MistakeReview | 错题审核 | PendingReview, ReviewDetail, ReviewAction, CompleteReview, MistakeList, ReturnMistake, AddMistakeItem |
| Student | 学生管理 | SetDefaultStudent |
| Image | 图片服务 | ImageProxy |
| EnumOptions | 枚举选项 | EnumOptions |

## Auth (认证)

| 功能 | 说明 | 文档 |
|------|------|------|
| SmsLogin | 短信验证码登录 | [SmsLogin/01-FEATURE.md](./Auth/SmsLogin/01-FEATURE.md) |
| SsoLogin | 单点登录 | [SsoLogin/01-FEATURE.md](./Auth/SsoLogin/01-FEATURE.md) |
| IdentityCallback | 身份回调 | [IdentityCallback/01-FEATURE.md](./Auth/IdentityCallback/01-FEATURE.md) |
| CheckTeacher | 教师身份检查 | [CheckTeacher/01-FEATURE.md](./Auth/CheckTeacher/01-FEATURE.md) |
| GetCurrentUser | 获取当前用户 | [GetCurrentUser/01-FEATURE.md](./Auth/GetCurrentUser/01-FEATURE.md) |

## Admin (管理)

| 功能 | 说明 | 文档 |
|------|------|------|
| TeacherManagement | 教师账号增删查 | [TeacherManagement/01-FEATURE.md](./Admin/TeacherManagement/01-FEATURE.md) |
| SubjectManagement | 教师科目管理 | [SubjectManagement/01-FEATURE.md](./Admin/SubjectManagement/01-FEATURE.md) |
| IdentityUserManagement | 身份用户搜索与授权 | [IdentityUserManagement/01-FEATURE.md](./Admin/IdentityUserManagement/01-FEATURE.md) |

## MistakeReview (错题审核)

| 功能 | 说明 | 文档 |
|------|------|------|
| PendingReview | 待审核列表 | [PendingReview/01-FEATURE.md](./MistakeReview/PendingReview/01-FEATURE.md) |
| ReviewDetail | 审核详情 | [ReviewDetail/01-FEATURE.md](./MistakeReview/ReviewDetail/01-FEATURE.md) |
| ReviewAction | 审核操作（确认/驳回） | [ReviewAction/01-FEATURE.md](./MistakeReview/ReviewAction/01-FEATURE.md) |
| CompleteReview | 完成审核 | [CompleteReview/01-FEATURE.md](./MistakeReview/CompleteReview/01-FEATURE.md) |
| MistakeList | 错题列表 | [MistakeList/01-FEATURE.md](./MistakeReview/MistakeList/01-FEATURE.md) |
| ReturnMistake | 退回错题 | [ReturnMistake/01-FEATURE.md](./MistakeReview/ReturnMistake/01-FEATURE.md) |
| AddMistakeItem | 添加错题 | [AddMistakeItem/01-FEATURE.md](./MistakeReview/AddMistakeItem/01-FEATURE.md) |

## Student (学生)

| 功能 | 说明 | 文档 |
|------|------|------|
| SetDefaultStudent | 设置默认学生 | [SetDefaultStudent/01-FEATURE.md](./Student/SetDefaultStudent/01-FEATURE.md) |

## Image (图片)

| 功能 | 说明 | 文档 |
|------|------|------|
| ImageProxy | 图片代理与缩略图 | [ImageProxy/01-FEATURE.md](./Image/ImageProxy/01-FEATURE.md) |

## EnumOptions (枚举选项)

| 功能 | 说明 | 文档 |
|------|------|------|
| EnumOptions | 枚举选项映射 | [EnumOptions/01-FEATURE.md](./EnumOptions/EnumOptions/01-FEATURE.md) |
