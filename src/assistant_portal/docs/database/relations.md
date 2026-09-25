# 数据关联关系

## 跨服务关联

```
┌─────────────────────────┐     ┌────────────────────────────┐
│  Identity Service        │     │  Assistant Portal           │
│  quantumzhou_identity    │     │  ruoyu_assistant            │
│  ─────────────────       │     │  ────────────────           │
│  accounts.id (UUID) ◄───┼─────┼── assistant_accounts.user_id │
│  accounts.phone          │     │  assistant_accounts.phone   │
└─────────────────────────┘     └────────────────────────────┘
                                          │
                                          │ 物理外键（CASCADE）
                                          ▼
                                ┌────────────────────────────┐
                                │  assistant_subjects         │
                                │  assistant_id → accounts.id │
                                │  subject (1-9)              │
                                └────────────────────────────┘
                                          │
                                          │ 互斥校验（应用层）
                                          ▼
                                ┌────────────────────────────┐
                                │  Teacher Portal            │
                                │  ruoyu_study_teacher       │
                                │  ─────────────             │
                                │  teacher_accounts.user_id  │
                                └────────────────────────────┘
```

## 关联规则

| 关联 | 类型 | 说明 |
|------|------|------|
| `assistant_accounts.user_id` → `identity.accounts.id` | 逻辑外键 | 跨服务，无物理约束 |
| `assistant_subjects.assistant_id` → `assistant_accounts.id` | 物理外键 | CASCADE 删除 |
| `assistant_accounts.user_id` ↔ `teacher_accounts.user_id` | 互斥 | 应用层校验，一个 Identity 账户不能同时存在 |

## 不存在关联的表

- 不与 `ruoyu_study_mistake` / `ruoyu_study_student` 直接关联（原 `ruoyu_study_questionbank` 已随 QuestionBank 迁出为外部仓库 Quaestura，ADR-0011）
- Mistake / DocLibrary / Quaestura（原 QuestionBank，外部仓库）通过 BFF 调用，业务数据归各自服务所有
