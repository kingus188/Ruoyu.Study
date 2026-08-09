# ADR-0007: 作业批注只保存当前 JSON 文档

- 状态：Accepted
- 日期：2026-08-09
- 修订：取代 ADR-0006 的追加式 Revision、历史渲染图兼容和版本编号决定；学生原图与 JSON 为权威数据的决定保持不变。

## 背景

在线批改界面已经允许教师重新进入后选择、移动、缩放或删除以前保存的 mark。产品不再提供版本历史入口，也不需要展示或统计一张图片保存过多少次。继续维护 Revision 序号、历史完整文档和历史合成 JPEG 会把实现细节误呈现为业务含义，并保留无实际用途的数据和对象。

## 决策

1. 每张 Submission 原图最多对应一条 `homework_annotation`，其中 `document_json` 保存当前完整批注文档。
2. 保存直接替换该行的当前 JSON，不追加 Revision，不记录或返回批阅次数，也不提供历史 Revision 查询和整版回退 API。
3. 每个 mark 的稳定 `id` 和 `batchId` 保留。教师重新进入编辑器后仍可对以前保存的单个元素执行选择、移动、缩放和删除；这些操作修改当前 JSON。
4. 乐观并发使用随机 UUID `edit_token`。客户端保存时提交读取到的 token，成功后获得新 token；token 只检测数据是否已变化，不排序、不计数、不向界面表达版本含义。
5. Homework 启动升级先把每条旧批注当前指针指向的 `document_json` 迁入 `homework_annotation`，再删除 `current_revision_id`、`current_revision_number` 和 `homework_annotation_revision`。旧 Revision 历史随表删除，当前批注和学生原图保留。
6. Homework 图片引用接口只返回学生原图。Admin Portal 启动后扫描并自动删除严格匹配 `uploads/homework/{homeworkId}/{studentId}/reviews/{revisionId}.jpg` 的旧派生图；删除原图时由 OSS 组件一并删除关联缩略图。其他作业图片不在此清理范围。
7. Student 不再提供批改渲染图转正和补偿删除接口。若未来需要导出图片，应从学生原图和当前 JSON 按需生成，不恢复永久 Revision 图片链路。

## 结果

- 缩略图和 API 都不再暴露“第几版”或“批阅多少次”。
- 一张学生原图只保留一份当前批注 JSON，保存次数不再形成业务数据。
- 教师仍可继续编辑以前保存的元素，但不再恢复被后续保存覆盖的整版历史。
- Homework、Teacher Web/API、Student 和 Admin API 需要协同更新；数据库迁移由 Homework 启动自动执行，旧派生图由 Admin API 启动清理自动执行。
