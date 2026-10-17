# 错题管理 — 详细需求规格 (SPEC)

> **Portal 特有逻辑**：本模块为 user_portal 本地 MistakeController（学生端 list / get / delete），不属于共享库。错题相关的共享逻辑（上传 / 审核）已迁移至 common 共享库文档（[MistakeUploadBff](../../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)、[MistakeReviewBff](../../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)），本控制器保留在 user_portal 本地。
>
> **学生归属**：list 只接受当前账户可访问的 `studentId`，get / delete 只处理属于这些学生的错题；否则返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)）。

## 功能概述和用户故事

作为学生用户，我希望查看和管理我的错题，以便跟踪学习进度和复习。

补充约束：仅 Confirmed 状态的错题在列表中可见；已确认错题不可删除。

## 功能要求清单

- [ ] FR-01：分页查询已确认错题列表（支持学科/年级筛选）
- [ ] FR-02：查询错题详情
- [ ] FR-03：删除错题（仅未确认状态可删）
- [ ] FR-04：学科筛选 UI 仅在学生已开通 ≥2 个学科时显示；只有 1 个学科时不显示选择器，查询时自动使用该唯一学科

## 详细的验收标准

### AC-FR-01：错题列表

- **Given** studentId 非空，Mistake Service 可用
- **When** 调用 GET /api/mistake/list?studentId={id}&page=1&pageSize=10
- **Then** 返回 200，包含分页数据，每条错题含 id、subject、grade、thumbnailUrl、imageUrl、description(rootCause)
- **注意**：subject 和 grade 查询参数使用数字编码（1-9 / 1-12），与 teacher_portal 保持一致
- **注意**：列表不显示状态标签（错题本中所有错题均为 Confirmed 状态，状态标签多余）
- **注意**：卡片描述区域显示 rootCause（description 字段），当 rootCause 为空时不显示任何文字（不显示"其他"兜底）

- **Given** studentId 为空
- **When** 调用 GET /api/mistake/list
- **Then** 返回 400，"缺少学生ID"

- **Given** pageSize > 50
- **When** 调用 GET /api/mistake/list?pageSize=100
- **Then** pageSize 被限制为 50

- **Given** Mistake Service 不可用
- **When** 调用 GET /api/mistake/list
- **Then** 返回 502

### AC-FR-04：学科筛选 UI 显示规则

- **Given** 学生已开通 ≥2 个学科（如 [数学, 语文]）
- **When** 进入"错题本"分类
- **Then** 显示学科筛选标签条（含每个学科按钮），点击切换 `selectedSubject`
- **And** 加载完成后 `selectedSubject` 自动选中第一个学科

- **Given** 学生仅开通 1 个学科（如 [数学]）
- **When** 进入"错题本"分类
- **Then** **不显示**学科筛选标签条
- **And** `selectedSubject` 自动设为该唯一学科，查询错题时携带 `subject` 参数

- **Given** 学生未开通任何学科
- **When** 进入"错题本"分类
- **Then** **不显示**学科筛选标签条
- **And** `selectedSubject` 保持 null，查询时不传 `subject` 参数（返回空列表）

### AC-FR-02：错题详情

- **Given** 错题 ID 存在
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200，包含完整错题信息（含 imageUrls、thumbnailUrls、subjectName、gradeName、description/rootCause）
- **注意**：详情页面**仅在底部 `detail-tags` 区显示一个小组件版本的学科和年级标签**（无"学科"/"年级"文字前缀，使用中文名称）
- **注意**：详情页面**不显示**"学科"和"年级"两个大标签的 detail-meta-item（避免与底部 chips 重复）
- **注意**：详情页面不显示 imageCount（图片数量），仅显示图片本身和导航
- **注意**：详情页面**显示错题原因**（只读，来自 description/rootCause 字段），若数据库中无原因则留白、不显示任何占位文字
- **注意**：错题不再显示"错误类型"字段（ErrorType 已下线，由 rootCause 取代）

- **Given** 错题 ID 不存在
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200，success=false，"错题不存在或无权操作"

### AC-FR-03：删除错题

- **Given** 错题存在且 ReviewStatus ≠ Confirmed
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，success=true，"删除成功"

- **Given** 错题存在且 ReviewStatus = Confirmed
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，success=false，"该错题已确认，无法删除"

- **Given** 错题不存在
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，success=false，"错题不存在或无权操作"

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 所有接口需要认证 |
| 可靠性 | Mistake Service 不可用时返回 502 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：studentId 为空、Mistake Service 不可用、错题不存在、已确认错题删除
- **当前无测试覆盖**：MistakeControllerTests.cs 不存在
