# ruoyu.student 关键跨服务流程

## 1. 登录后解析可操作学生

适用场景：`user_portal`、`teacher_portal`

```text
User            Portal          Identity            Student
 |                |                 |                   |
 |---login------->|                 |                   |
 |                |---validate----->|                   |
 |                |<--account_id---|                   |
 |                |---GetStudentsByIdentityAccountId-->|
 |                |<--student_list--|                   |
 |<--selectable---|                 |                   |
    student ctx
```

关键点：

- 登录与会话归 Identity / Portal
- 学生上下文归 `student`
- `student` 返回的是学生域数据，不是账户认证数据

## 2. 学生上传图片并进入分析链路

适用场景：`user_portal` 上传错题图片

```text
User     Portal     Student     OSS     Worker     VL      Mistake
 |         |          |         |        |         |         |
 |--upload-->|        |         |        |         |         |
 |         |--stage-->|         |        |         |         |
 |         |         |--save--->|        |         |         |
 |         |         |<--path--|        |         |         |
 |         |         |                  |         |         |
 |         |--UploadImagesByPaths----->|         |         |
 |         |         |--create_record+fingerprint  |       |
 |         |         |--enqueue------->|         |         |
 |         |<--record-|                |         |         |
 |         |         |                  |         |         |
 |         |         |                  |--analyze-------->|
 |         |         |                  |<--groups--------|
 |         |         |                  |         |         |
 |         |         |                  |--SubmitMistakeUpload------>|
 |         |         |                  |<--created_item_ids--------|
```

关键点：

- `user_portal` 负责文件接入
- `student` 负责上传记录、去重、入队
- `mistake` 负责错题条目创建

## 3. 教师或后台审核完成后回清上传记录

适用场景：`teacher_portal` 审核链路、`admin_portal` 后台处理链路

```text
Teacher    Portal     Mistake    Student     OSS
  |          |          |          |          |
  |--review->|          |          |          |
  |          |--complete_review-->|          |
  |          |          |--RemoveImagesFromRecord-->|
  |          |          |          |--update_record|
  |          |          |          |--delete_OSS-------->|
  |          |          |          |<--deleted---|
  |          |          |<--remaining_count----|
  |          |<--review_completed--|          |
```

关键点：

- 审核状态主责在 `mistake`
- 图片容器主责在 `student`
- Student 清理失败应允许补偿，不应破坏整体审核结果

## 4. 后台维护学生主数据

适用场景：`admin_portal`

```text
Admin     Portal     Identity    Student
  |          |          |          |
  |--create-->|         |          |
  |          |--resolve_account-->|
  |          |<--account_info----|
  |          |--CreateStudent-->|
  |          |<--student-------|
  |<--result-|          |          |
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
