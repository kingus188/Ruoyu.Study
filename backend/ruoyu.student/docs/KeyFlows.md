# ruoyu.student 关键跨服务流程

## 1. 登录后解析可操作学生

适用场景：

- `user_portal`
- `teacher_portal`

```mermaid
sequenceDiagram
    participant User as User
    participant Portal as Portal Backend
    participant Identity as QuantumZhou.Identity
    participant Student as ruoyu.student

    User->>Portal: login
    Portal->>Identity: validate session / user
    Identity-->>Portal: identity_account_id
    Portal->>Student: GetStudentsByIdentityAccountId(identity_account_id)
    Student-->>Portal: student list
    Portal-->>User: selectable student context
```

关键点：

- 登录与会话归 Identity / Portal
- 学生上下文归 `student`
- `student` 返回的是学生域数据，不是账户认证数据

## 2. 学生上传图片并进入分析链路

适用场景：

- `user_portal` 上传错题图片

```mermaid
sequenceDiagram
    participant User as User
    participant Portal as user_portal
    participant Student as ruoyu.student
    participant OSS as OSS
    participant Worker as UploadAnalysisWorker
    participant VL as VL Provider
    participant Mistake as ruoyu.mistake

    User->>Portal: upload images
    Portal->>OSS: save staged images
    Portal->>Student: UploadImagesByPaths(staging_paths, student_id, comments)
    Student->>Student: create image_upload_record + image_fingerprint
    Student-->>Portal: upload record created
    Student->>Worker: enqueue analysis
    Worker->>VL: analyze images
    VL-->>Worker: grouped result
    Worker->>Mistake: SubmitMistakeUpload(student_id, subject, grade, image_paths, source_upload_id)
    Mistake-->>Worker: created_item_ids
```

关键点：

- `user_portal` 负责文件接入
- `student` 负责上传记录、去重、入队
- `mistake` 负责错题条目创建

## 3. 教师或后台审核完成后回清上传记录

适用场景：

- `teacher_portal` 审核链路
- `admin_portal` 后台处理链路

```mermaid
sequenceDiagram
    participant Teacher as Teacher/Admin
    participant Portal as teacher_portal/admin_portal
    participant Mistake as ruoyu.mistake
    participant Student as ruoyu.student
    participant OSS as OSS

    Teacher->>Portal: complete review
    Portal->>Mistake: CompleteUploadReview
    Mistake->>Student: RemoveImagesFromRecord(record_id, student_id, image_paths)
    Student->>Student: update image_upload_record and image_fingerprint
    Student->>OSS: delete removed images
    Student-->>Mistake: record_deleted / remaining_image_count
    Mistake-->>Portal: review completed
```

关键点：

- 审核状态主责在 `mistake`
- 图片容器主责在 `student`
- Student 清理失败应允许补偿，不应破坏整体审核结果

## 4. 后台维护学生主数据

适用场景：

- `admin_portal`

```mermaid
sequenceDiagram
    participant Admin as Admin
    participant Portal as admin_portal
    participant Student as ruoyu.student
    participant Identity as QuantumZhou.Identity

    Admin->>Portal: create/update student
    Portal->>Identity: optional resolve usernames or account info
    Identity-->>Portal: account info
    Portal->>Student: CreateStudent / UpdateStudent / LinkIdentityAccount
    Student-->>Portal: student profile / relation updated
    Portal-->>Admin: operation result
```

关键点：

- Identity 账户信息归 Identity
- 学生与账户映射归 `student`
- 后台页面展示可能拼接 Identity 用户名，但不把用户名持久化为 student 主数据

## 5. 读这些流程时要注意什么

- Portal 是 BFF，不是学生主数据源
- `student` 不是错题主数据源
- `mistake` 不是上传记录主数据源
- OSS 不是业务真相来源，只是对象存储
