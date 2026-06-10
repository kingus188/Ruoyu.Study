# 科目管理 — 约定与规范 (CONVENTIONS)

## 命名约定

- 科目值：int (1-9)
- 可用科目列表硬编码在 AdminController.GetAvailableSubjects 中

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| 科目为空 | "At least one subject is required" |
| 科目值越界 | "Invalid subject value: {s} (must be 1-9)" |
| 教师不存在 | "Teacher not found" |
