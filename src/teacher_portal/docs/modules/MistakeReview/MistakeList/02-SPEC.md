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
- [ ] FR-09：**教师**可在审核错题时（PendingReview）触发 AI 重新分析根因
- [ ] FR-10：**教师**可在已确认错题详情页（Confirmed）触发 AI 重新分析根因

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

### AC-FR-09：审核时触发 AI 重新分析（教师专属，异步版）

- **Given** 教师打开 PendingReview 错题审核详情
- **And** 教师对当前 AI 生成的根因不满意
- **When** 教师在 ReviewDetail 点击"AI 重新分析"按钮
- **And** （可选）输入补充描述
- **And** 点击"开始分析"
- **Then** 前端调用 `POST /api/mistake/{id}/reanalyze?studentId={sid}`，body 含 `teacherDescription`
- **Then** 后端**立即**返回 202 + `{ jobId }`（不再同步等待 VL）
- **Then** 弹窗立即关闭；卡片角标显示"AI 重新分析中"
- **Then** 前端每 5 秒调用 `GET /api/mistake/reanalyze/jobs?ids=...` 批量查询
- **Then** Job 完成时：详情页根因 textarea 刷新，toast 提示"AI 重新分析成功"，角标消失
- **Then** 期间教师可继续审核其他错题、刷新页面、关闭浏览器（job 状态由后端持有）
- **And** `review_status` 仍为 `PendingReview`（不重置）
- **And** 不会调用 Student 服务（图片路径不变）

### AC-FR-10：详情页触发 AI 重新分析（教师专属，异步版）

- **Given** 教师查看已确认错题（Confirmed 状态）详情
- **When** 教师点击"AI 重新分析"按钮
- **And** （可选）输入补充描述
- **And** 点击"开始分析"
- **Then** 同 AC-FR-09，但 `review_status` 仍为 `Confirmed`
- **And** 提交后弹窗立即关闭，无需等待

> **前端实现约束（2026-06-26 bug fix）**：`RecordList.handleReanalyzed` 中 `applyToItem` 必须同时设置 `rootCause` 和 `description` 字段——`RecordCard` 展示的是 `description`，只设 `rootCause` 会导致卡片不更新。Job 完成后仅就地更新 `recordList` / `detailData` / `selectedRecord` 中对应项的数据字段，**不**改变列表项顺序（避免列表顺序跳动）。

### AC-FR-11：刷新页面后角标恢复

- **Given** 教师有 1 个 Job 处于 `Running` 状态
- **And** 教师刷新浏览器页面
- **When** 教师进入错题列表/审核页
- **Then** 前端调用 `GET /api/mistake/reanalyze/active-jobs`
- **Then** 响应包含该 Job
- **Then** 对应卡片角标显示"AI 重新分析中"
- **And** 5 秒轮询继续进行

### AC-FR-12：鉴权边界（关键约束）

- **Given** Portal 管理端（ADR-0030；原 Ruoyu.Admin 已停用，`api/admin/*` 路由已删除）
- **When** 检查管理端能力面
- **Then** **不**存在错题 AI 重新分析入口（管理端**不可**调用此功能）
- **And** 不存在 `api/admin/mistake/{id}/reanalyze`、`api/admin/mistake/reanalyze/jobs`、`api/admin/mistake/reanalyze/active-jobs`
- **Given** teacher_portal BFF
- **When** 扫描 `api/mistake` 路径
- **Then** 存在以下 3 个路由：
  - `POST /api/mistake/{id}/reanalyze`
  - `GET /api/mistake/reanalyze/jobs?ids=...`
  - `GET /api/mistake/reanalyze/active-jobs`
- **And** 端点从 JWT 提取 `reviewer_id`，不接受请求体传入（防伪）
- **And** 教师只能看/触发自己提交的 Job（跨教师隔离）

### AC-FR-13：教师描述可选

- **Given** 教师未输入补充描述
- **When** 点击"AI 重新分析"按钮（不输入任何内容）
- **Then** 提交成功；Job 创建时 `teacher_description = null`
- **And** VL 仍被调用（prompt 中不包含教师描述部分）
- **And** 最终仍返回新根因

### AC-FR-14：VL 失败处理（异步版）

- **Given** 教师点击"AI 重新分析"
- **And** Job 入队后 VL API 返回失败（如超时、500 错误）
- **When** 后台 Hosted Service 处理 Job
- **Then** Job `Status = Failed`，`error_message` 含失败原因
- **Then** 前端轮询拿到 `status: "Failed"`，卡片角标变为"分析失败"
- **And** 详情页 toast 提示"AI 重新分析失败"
- **And** 原根因**未**被修改（页面显示原内容）
- **And** 教师可再次提交重新分析（新一轮 Job 入队）

## 测试策略

- 已有测试覆盖：MistakeControllerTests.MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects
