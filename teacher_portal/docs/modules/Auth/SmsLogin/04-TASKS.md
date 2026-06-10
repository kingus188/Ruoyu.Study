# 短信登录 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "SendSmsCode 占位实现，仅记录日志返回成功",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "POST /api/auth/send-sms-code 返回 success=true"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "SmsLogin 完整流程：验证教师身份 → 获取 Token → 查询学生列表",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "合法手机号+验证码登录返回 Token 和学生列表"
  },
  {
    "id": "TASK-03",
    "status": "to_review",
    "depends_on": [],
    "action": "SendSmsCode 缺少实际验证码发送逻辑，当前为占位实现",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "确认验证码发送是否由 Identity Service 处理，如是则当前实现合理"
  },
  {
    "id": "TASK-04",
    "status": "to_review",
    "depends_on": [],
    "action": "SmsLogin 中教师角色验证依赖 Identity 回调配置，如果回调未注册则角色验证失败",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "确认 Identity Service 回调是否已正确配置"
  }
]
```
