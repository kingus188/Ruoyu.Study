# ADR-0005: 一次性作业图片转正与引用主责

- 状态：Accepted
- 日期：2026-08-07
- 后续修订：第 7 条中教师批改渲染图的保存决定先由 ADR-0006 取代，现行决定见 [ADR-0007](./0007-homework-annotation-current-document.md)；其他决定继续有效。
- 后续修订（2026-10-17）：第 1–5 条同样适用于周期性打卡的每日提交，目标路径沿用 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`，不增加日期段（`partId` 已保证唯一，日期由提交行记录）。旧页面提交的暂存路径仅在 BFF 中作为 `partIds` 的兼容写法；已存储暂存路径的历史打卡行不迁移、保持可读，并继续出现在 Homework 引用快照中。详见 [User Portal 每日打卡提交](../../src/user_portal/docs/modules/Homework/DailyCheckInSubmission.md) 与 [Homework 周期性打卡提交](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/PeriodicCheckInSubmission.md)。

## 背景

User Portal 的分片上传接口只生成 `uploads/staging/{partId}/upload.jpg`。若浏览器把暂存路径直接写入 Homework，暂存清理会破坏已提交作业；同时 Admin OSS 审计只读取 Student 上传记录和 Mistake 引用，会把 Homework 正式图片误判为孤儿对象。

## 决策

1. 浏览器提交一次性作业时只发送 `partIds`，不得声明最终 OSS 路径。
2. User Portal BFF 先验证当前账号可访问的 Student，再调用 Student HTTP API 将暂存图片转正。
3. Student 是 OSS 写操作代理，转正目标固定为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`；单次最多 9 张，复制全部成功后删除暂存源。重试时已存在的目标视为成功。
4. BFF 只把 Student 返回的正式路径提交给 Homework；Homework 再校验每个路径都位于当前作业和学生的专属前缀内。
5. Homework 提交失败时，BFF 调用 Student 的受限删除接口补偿本次正式图片。
6. Homework 是一次性作业图片引用的事实主责，通过只读分页接口向 Admin OSS 审计提供所有引用路径。Homework 引用服务不可用时，审计必须失败关闭，不能把未知对象当成孤儿删除。
7. 教师批改渲染图沿用 Student OSS 写代理，但使用独立 `reviews/{revisionId}.jpg` 路径和受限转正/删除接口；Homework 独立拥有原图关联、矢量批注文档、版本历史及全部批改图引用。教师批改不得覆盖 `homework_detail.image_paths`。

## 结果

- 暂存对象与业务正式对象的生命周期分离。
- 客户端不能伪造其他学生或其他作业的 OSS 路径。
- Homework 数据删除与 OSS 删除仍是最终一致性；当前补偿覆盖“转正成功、Homework 提交失败”的窗口。
- Admin Portal 新增 `HomeworkService:Url` 配置依赖。
