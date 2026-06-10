# 审核详情 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：按 sourceUploadId 获取上传记录下所有错题条目
- [ ] FR-02：按错题 ID 获取单条详情

## 详细的验收标准

### AC-FR-01：上传记录详情
- Given sourceUploadId 存在
- When 调用 GET /api/mistake/review-detail/{sourceUploadId}
- Then 返回该上传记录下所有错题条目，含 sourceRegions 和 boundingBox

### AC-FR-02：单条详情
- Given 错题 ID 存在
- When 调用 GET /api/mistake/{id}
- Then 返回该条目的详细信息

## 测试策略

- [当前无测试覆盖]
