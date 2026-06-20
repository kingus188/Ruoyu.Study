# 审核详情 — 详细需求规格 (SPEC)

## 功能要求清单

- [x] FR-01：按错题 ID 获取单条详情（GET /api/mistake/{id}）
- [x] FR-02：前端 ReviewDetail.vue 抽屉展示详情（图片、根因、科目/年级）
- [x] FR-03：逐条确认（POST /api/mistake/review-item, reviewStatus=2）
- [x] FR-04：逐条驳回（POST /api/mistake/review-item, reviewStatus=3）
- [x] FR-05：确认/驳回时可编辑 rootCause、grade、subject

## 详细的验收标准

### AC-FR-01：单条详情
- Given 错题 ID 存在
- When 调用 GET /api/mistake/{id}
- Then 返回该条目的详细信息，含 imageUrls、root_cause、subject、grade

### AC-FR-02：前端详情抽屉
- Given 待审核列表中点击某条错题
- When ReviewDetail 抽屉打开
- Then 显示大图（支持导航和缩略图条）、错误根因（可编辑 textarea）、科目/年级（下拉选择器）、确认/驳回按钮

### AC-FR-03：单条确认
- Given 错题 ID 存在，reviewStatus=2
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 确认成功，前端关闭抽屉并刷新列表

### AC-FR-04：单条驳回
- Given 错题 ID 存在，reviewStatus=3
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 驳回成功，前端关闭抽屉并刷新列表

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 ReviewItem 相关测试
