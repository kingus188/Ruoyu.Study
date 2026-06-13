# 单点登录 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "SSO 完整流程：来源验证 → Token 交换 → 角色验证 → HTML 响应",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "合法 refreshToken + teacher 角色返回 HTML 写入 localStorage"
  },
  {
    "id": "TASK-02",
    "status": "to_review",
    "depends_on": [],
    "action": "Token 通过 HTML 内联 JS 写入 localStorage，存在 XSS 风险",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "评估是否需要对 Token 值进行 HTML 转义"
  }
]
```
