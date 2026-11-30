# 错题列表 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：按学生 ID 查询已确认错题
- [ ] FR-02：按教师科目过滤
- [ ] FR-03：支持单科目参数过滤，不指定科目时返回教师所有授权科目的错题
- [ ] FR-04：分页返回（使用 gRPC 原生分页）
- [ ] FR-05：列表项显示根因分析（rootCause），而非错误类型名称
- [ ] FR-06：错题详情接口返回学科/年级的中文名称（ErrorType 已下线，不再返回）
- [ ] FR-07：详情页只显示一个小组件版本的学科和年级标签（避免与详情卡片重复）
- [ ] FR-08：详情页显示只读的错题原因（rootCause），可留白
- FR-09、FR-10（AI 重新分析根因）：已移除（2026-11-30），见下方说明

## 详细的验收标准

### AC-FR-01：查询错题
- Given studentId 有效，教师有科目
- When 调用 GET /api/mistake/list?studentId=xxx（不传 subject 参数）
- Then 返回该学生已确认的错题列表（教师所有授权科目），每条包含 description=rootCause

### AC-FR-02：科目过滤
- Given 教师有科目 [2,3,4]，请求 subject=2
- When 调用 GET /api/mistake/list?studentId=xxx&subject=2
- Then 仅返回科目 2 的错题
- Given 教师有科目 [2,3,4]，不传 subject 参数
- When 调用 GET /api/mistake/list?studentId=xxx
- Then 返回科目 2,3,4 的所有错题（前端"全部"按钮选中时不传 subject 参数）
- Given 教师仅 1 个授权科目
- Then 前端**不显示**科目筛选条（`teacherSubjects.length > 1` 不满足）
- And `selectedSubject` 自动设为该唯一科目，查询时携带 `subject` 参数

### AC-FR-03：分页查询
- Given 学生有 100 条错题
- When 调用 GET /api/mistake/list?studentId=xxx&page=2&pageSize=20
- Then 返回第 21-40 条错题，total=100，totalPages=5

### AC-FR-05：显示根因分析
- Given 错题条目有 rootCause
- When 列表渲染
- Then 卡片描述区域显示 rootCause 文本，而非 errorTypeName
- Given 错题条目无 rootCause（空字符串或 null）
- When 列表渲染
- Then 卡片描述区域不显示任何文字（不显示"其他"兜底）

### AC-FR-06：详情接口字段
- Given 错题 ID 存在
- When 调用 GET /api/mistake/{id}
- Then 返回 200，data 包含 subjectName、gradeName、rootCause 字段，且名称为中文
- And 不再返回 errorTypeName（ErrorType 已下线）

### AC-FR-07：详情页学科/年级显示
- Given 错题详情数据加载完成
- When 详情抽屉打开
- Then 抽屉底部 `detail-tags` 区显示一个**小标签**版本的学科和年级（无"学科"/"年级"文字前缀）
- And 详情页**不显示**带"学科"/"年级"文字标签的 detail-meta-item（避免与底部 chips 重复）
- And 学科和年级必须显示中文名称（如"数学"、"初一"），不得显示为枚举数字

### AC-FR-08：详情页错题原因显示
- Given 错题详情数据加载完成
- When 详情抽屉打开
- Then 详情页显示**只读**的错题原因（来自 rootCause 字段）
- Given 错题的 rootCause 为空字符串或 null
- When 详情抽屉打开
- Then 错题原因区域**留白**，不显示任何占位文字

> **历史变更**：原 FR-09/AC-FR-09（详情页错误类型为"其他"时不显示）于 2026 年 6 月因 ErrorType 字段完全下线而废弃，编号已释放并被当前 FR-09（审核时 AI 重新分析）复用，详见 [ruoyu.common/constants.md](../../../../../ruoyu.common/docs/constants.md) 历史记录。

### AC-FR-09 ~ AC-FR-14：AI 重新分析根因（已移除）

旧版根因重分析（`/api/mistake/{id}/reanalyze`、`reanalyze/jobs`、`reanalyze/active-jobs`，前端 5 秒轮询与卡片角标）已于 2026-11-30 移除：能力 `canLegacyReanalyze` 一直为 false，上游 Emenda 端点已在 Emenda #23 删除。按整次上传提示重新分析见 [Emenda 工作区](../../../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md)。

## 测试策略

- 已有测试覆盖：MistakeControllerTests.MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects
