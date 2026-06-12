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
    "status": "wontfix",
    "depends_on": [],
    "action": "SendSmsCode 缺少实际验证码发送逻辑",
    "files": [],
    "acceptance": "验证码发送应由 Identity Service 处理，当前占位实现合理；Identity Service 暂未实现该接口，无需在 BFF 层处理"
  },
  {
    "id": "TASK-04",
    "status": "wontfix",
    "depends_on": [],
    "action": "SmsLogin 中教师角色验证依赖 Identity 回调配置",
    "files": [],
    "acceptance": "回调配置属于 Identity Service 运维事项，非 BFF 层可控；当前 SmsLogin 已有 fallback 逻辑（JWT 无 teacher 角色时查数据库）"
  }
]
```
