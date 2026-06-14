# 数据主责 (DataOwnership)

## 本服务拥有的数据实体

| 实体 | 表名 | 说明 | 代码路径 |
|------|------|------|----------|
| TeacherAccount | teacher_accounts | 教师账号信息 | backend/Database/Entity/TeacherAccount.cs |
| TeacherSubject | teacher_subjects | 教师科目关联 | backend/Database/Entity/TeacherSubject.cs |

## 本服务引用的外部数据（只读引用）

| 数据 | 来源服务 | 引用方式 | 说明 |
|------|----------|----------|------|
| 用户身份信息 | Identity Service | gRPC GetToken / HTTP search | 登录时获取 Token 和用户信息，管理页搜索用户 |
| 学生信息 | Student Service | gRPC GetStudentsByIdentityAccountId | 登录时获取关联学生列表 |
| 错题条目 | Mistake Service | gRPC 各种查询 | 审核流程中查询和操作错题 |
| 上传记录 | Student Service | gRPC MarkUploadRecordAsReturned 等 | 审核完成后清理上传记录 |
| 图片文件 | Student/Mistake Service | gRPC GetPresignedUrl | 通过预签名 URL 读取和展示图片 |

## 禁止双写

- 本服务**绝对不能**直接写入 Identity Service 的数据库
- 本服务**绝对不能**直接写入 Student Service 的数据库
- 本服务**绝对不能**直接写入 Mistake Service 的数据库
- 对下游数据的修改必须通过 gRPC 接口进行
