# 错题列表 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：按学生 ID 查询已确认错题
- [ ] FR-02：按教师科目过滤
- [ ] FR-03：支持科目参数过滤
- [ ] FR-04：分页返回

## 详细的验收标准

### AC-FR-01：查询错题
- Given studentId 有效，教师有科目
- When 调用 GET /api/mistake/list?studentId=xxx
- Then 返回该学生已确认的错题列表

### AC-FR-02：科目过滤
- Given 教师有科目 [2,3,4]，请求 subject=2,4
- When 调用 GET /api/mistake/list?studentId=xxx&subject=2,4
- Then 仅返回科目 2 和 4 的错题

## 测试策略

- 已有测试覆盖：MistakeControllerTests.MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects
