# 迁移历史

## 迁移清单

| 迁移名 | 时间戳 | 说明 |
|--------|--------|------|
| InitialCreate | 20260505102310 | 初始数据库结构，创建 teacher_accounts 表 |
| AddTeacherSubjectField | 20260509110000 | 在 teacher_accounts 表添加 subject 整数字段（过渡迁移） |
| AddTeacherSubjectsTable | 20260511000000 | 删除 teacher_accounts.subject 列，创建 teacher_subjects 表 |
| AddLoginQuotes | 20261106203827 | 创建 login_quote 表（教师登录页激励语轮换池，text 唯一）；Down 删除该表并丢失轮换池，旧版本程序忽略该表 |

## 迁移文件路径

- backend/Database/Migrations/20260505102310_InitialCreate.cs
- backend/Database/Migrations/20260509110000_AddTeacherSubjectField.cs
- backend/Database/Migrations/20260511000000_AddTeacherSubjectsTable.cs
- backend/Database/Migrations/20261106203827_AddLoginQuotes.cs

## 应用迁移

```bash
cd backend
dotnet ef database update
```

## 创建新迁移

```bash
cd backend
dotnet ef migrations add MigrationName
```

## 回滚迁移

```bash
cd backend
dotnet ef database update PreviousMigrationName
```

## 注意

应用启动时会自动执行数据库初始化（Program.cs 中调用 DatabaseInitializer.InitializeAsync），包括自动应用待处理的迁移。

## Teacher student portal access

`AddStudentPortalAccess` adds `teacher_accounts.student_portal_enabled` as a non-null boolean with default false. Deploy the Teacher Portal migration before the updated student BFF and clients. On legacy databases with stamped migration history, startup also adds the missing column. A change of linked account clears the grant. The account must also have learner mappings to enter the student workspace.
