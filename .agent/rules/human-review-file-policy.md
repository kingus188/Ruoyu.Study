# 人工审核文件规则

## 目标

- 各项目 `docs/` 下最终只保留一个需要人工查看的留存文件。
- 该文件只记录本轮结束后仍需人工确认、人工补证、人工决策或人工处理外部限制的事项。

## 标准文件

- 统一文件路径：`docs/HumanReview.md`
- 若本轮结束后不存在任何人工遗留事项，直接删除 `docs/HumanReview.md`

## 内容边界

- 只允许保留仍需人工介入的事项。
- 不保留本轮已完成事项、过程性记录、测试通过记录、提交记录、推送记录、历史整改说明或结果性总结。
- 每条事项至少写清：问题、已核查证据、为何仍需人工、建议人工下一步怎么确认或处理。

## 历史文件收敛

- 旧的 `docs/AgentReviewNotes.md`、`docs/AgentExecutionAudit.md`、`docs/AgentGeneralChangeAudit.md`、`docs/AgentAnnotationResolutionAudit.md` 在被触及时，应优先收敛到 `docs/HumanReview.md`。
- 收敛后，旧文件中若已无仍需人工介入的内容，应删除旧文件。
- 不允许在同一项目中同时长期保留多份面向人工审核的 agent 留存文件。
