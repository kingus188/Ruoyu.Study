# 枚举选项 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：返回 uploadStatuses 枚举
- [ ] FR-02：返回 grades 枚举
- [ ] FR-03：返回 subjects 枚举
- [ ] FR-04：返回 reviewStatuses 枚举
- [ ] FR-05：返回 errorTypes 枚举

## 详细的验收标准

### AC-FR-01~05：枚举返回
- Given 任意请求
- When 调用 GET /api/enum-options
- Then 返回包含 5 个枚举类别的对象，每个选项有 value/name/displayName

## 测试策略

- 已有测试覆盖：EnumOptionsControllerTests（验证各类别非空）
