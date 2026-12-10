# 关键流程 (KeyFlows)

## 流程 1：教师登录

教师提交账号密码或手机号验证码，Portal 调用 SignaCore 对应 password/sms grant。两种方式进入同一个认证后处理：校验成功必要字段 → 认证 userId 的本地教师身份（仅短信保留已验证手机号兼容）→ teacher 角色 → 短信资料回填 → userId 科目与学生查询 → 现有登录响应。

拒绝不返回令牌、不查学生、不回填资料。密码登录的展示手机号取本地记录，已有映射与科目不变；学生服务故障保留原空列表降级，无科目保持可登录。详细输入、输出、错误语义和验证见 [教师登录](../modules/Auth/Login.md)，共享 SSO、回调和 /me 行为沿用原契约。

## 流程 2：教师审核错题

待审错题在共享 Emenda 工作区内联处理：教师在题目卡片上确认收录，或用“不是错题”移除误识别的题目。请求经 `/api/emenda/extractions/{jobId}/questions/{questionId}/review` 与 `.../remove-mistake` 转发给 Emenda，规则见 [Emenda 工作区](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md)。旧的 `/api/mistake/review-item`、`add-item`、`review-detail` 与 `{id}/return` 端点已移除。
