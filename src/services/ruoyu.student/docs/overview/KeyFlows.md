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

## 2. 学生上传图片 → Mistake 轮询采集 → 错题创建

适用场景：`user_portal` 上传错题图片，Mistake 自动采集处理

```text
User     Portal     Student     OSS     Mistake(PollingWorker)     VL
 |         |          |         |              |                    |
 |--upload-->|        |         |              |                    |
 |         |--stage-->|         |              |                    |
 |         |         |--save--->|              |                    |
 |         |         |<--path--|              |                    |
 |         |         |                         |                    |
 |         |--UploadImagesByPaths----->|       |                    |
 |         |         |--create_record         |                    |
 |         |         |--classify(all=mistake)  |                    |
 |         |         |--set Processing        |                    |
 |         |<--record-|                       |                    |
 |         |         |                         |                    |
 |         |         |    [每 60 秒轮询]        |                    |
 |         |         |<--GetProcessingRecords--|                    |
 |         |         |--records-------------->|                    |
 |         |         |                         |--analyze---------->|
 |         |         |                         |<--groups-----------|
 |         |         |                         |--SubmitMistakeUpload(内部)
 |         |         |                         |--OSS copy uploads/→mistakes/
 |         |         |                         |--UpdateMistakeItem(paths)
 |         |         |<--RemoveProcessedImages-|                    |
 |         |         |--delete_paths           |                    |
 |         |         |--auto_delete_if_empty   |                    |
```

关键点：

- `user_portal` 负责文件接入
- `student` 负责上传记录、去重、分类（当前全部标记为 mistake）
- `mistake` 通过轮询主动获取 Processing 记录，VL 分析在 Mistake 侧完成
- `student` 不再调用 `mistake`，依赖方向为单向（mistake → student）

## 3. 教师审核通过/退回错题

适用场景：`teacher_portal` 审核链路

```text
Teacher    Portal     Mistake    Student     OSS
  |          |          |          |          |
  |--review->|          |          |          |
  |          |--ReviewMistakeItem->|          |
  |          |          |          |          |
  |          |  [通过]   |          |          |
  |          |          |--(图片已在 mistakes/) |
  |          |          |--update MistakeItem  |
  |          |<--success-|          |          |
  |          |          |          |          |
  |          |  [退回]   |          |          |
  |          |          |--delete MistakeItem  |
  |          |          |--OSS copy mistakes/→uploads/
  |          |          |--CreateReturnedRecord-->|
  |          |          |          |--create Returned record|
  |          |<--success-|          |          |
```

关键点：

- 审核通过：图片已在轮询阶段迁移到 mistakes/，无需额外 OSS 操作
- 审核退回：Mistake 将图片从 mistakes/ 迁回 uploads/，创建新的 Returned 上传记录
- 退回记录与原始上传记录无关，是全新的记录

## 4. 后台维护学生主数据

适用场景：User Portal 管理端（`/console/`，ADR-0030；原 Ruoyu.Admin 已停用）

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
