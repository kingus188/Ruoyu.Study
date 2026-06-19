# 错题列表 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：按学生 ID 查询已确认错题
- [ ] FR-02：按教师科目过滤
- [ ] FR-03：支持单科目参数过滤
- [ ] FR-04：分页返回（使用 gRPC 原生分页）

## 详细的验收标准

### AC-FR-01：查询错题
- Given studentId 有效，教师有科目
- When 调用 GET /api/mistake/list?studentId=xxx
- Then 返回该学生已确认的错题列表（默认使用教师的第一个科目）

### AC-FR-02：科目过滤
- Given 教师有科目 [2,3,4]，请求 subject=2
- When 调用 GET /api/mistake/list?studentId=xxx&subject=2
- Then 仅返回科目 2 的错题

### AC-FR-03：分页查询
- Given 学生有 100 条错题
- When 调用 GET /api/mistake/list?studentId=xxx&page=2&pageSize=20
- Then 返回第 21-40 条错题，total=100，totalPages=5

## 测试策略

- 已有测试覆盖：MistakeControllerTests.MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects
