# 待审核列表 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：获取待审核上传记录列表（分页，按科目过滤）
- [ ] FR-02：获取待审核错题条目列表（分页，含缩略图，按科目过滤）
- [ ] FR-03：科目权限过滤（仅返回教师负责的科目）

## 详细的验收标准

### AC-FR-01：上传记录列表
- Given 教师有科目 [1,2]，Mistake Service 返回科目 1 的待审核记录
- When 调用 GET /api/mistake/pending-reviews
- Then 返回分页结果，每条包含 sourceUploadId、subject、pendingCount

### AC-FR-02：条目列表
- Given 教师有科目 [1]，Mistake Service 返回待审核条目
- When 调用 GET /api/mistake/pending-items
- Then 返回分页结果，每条包含 id、thumbnailUrl、imageUrl、description(rootCause)

### AC-FR-03：科目权限
- Given 教师有科目 [1,2]，请求 subjects=99
- When 调用 GET /api/mistake/pending-items?subjects=99
- Then 交集为空，返回空列表

## 非功能需求

- pending-reviews 分页：默认 pageSize=10，最大 50
- pending-items 分页：默认 pageSize=20，最大 100
- pending-items 先获取全部再内存分页 [待优化]

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 PendingItems 相关测试
