# ErrorHandling — 错误处理

## 中间件管道（规划）

```
Request
  ↓
CorrelationIdMiddleware  →  注入 X-Correlation-Id
  ↓
UseCors
  ↓
UseAuthentication  →  JWT Bearer 验证
  ↓
UseAuthorization
  ↓
UseEndpoints
  ↓
Response
```

## 错误响应格式

所有 API 错误统一返回：

```json
{
  "success": false,
  "message": "<错误描述>",
  "errorCode": "<错误码>",
  "correlationId": "<请求追踪 ID>"
}
```

## HTTP 状态码

| 状态码 | 触发场景 |
|--------|---------|
| 400 | 请求参数错误 |
| 401 | 未认证 / Token 无效 |
| 403 | 已认证但角色不匹配（如非 assistant） |
| 404 | 资源不存在 |
| 409 | 状态冲突（如助教身份与教师身份冲突） |
| 502 | 下游服务不可达 |
| 503 | 助教身份校验暂不可用（共享错题端点，`STAFF_CHECK_UNAVAILABLE`） |
| 500 | 服务内部错误 |

## 错误码

| 错误码 | HTTP | 触发场景 |
|--------|------|---------|
| `ASSISTANT_NOT_REGISTERED` | 403 | 用户不在 assistant_accounts 表中 |
| `STAFF_FORBIDDEN` | 403 | 调用共享错题审核/上传端点的账户不是本 Portal 登记的助教（[规则](../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)） |
| `STAFF_CHECK_UNAVAILABLE` | 503 | 共享错题端点的助教身份校验暂不可用 |
| `MISTAKE_SUBJECT_FORBIDDEN` | 403 | 错题详情、补录或退回涉及的科目不在助教授权科目内（[规则](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#授权模型)） |
| `ASSISTANT_TEACHER_CONFLICT` | 409 | 该账户已是教师，不能成为助教 |
| `IDENTITY_CALLBACK_FAILED` | 502 | Identity 回调失败 |
| `IDENTITY_TOKEN_INVALID` | 401 | Identity 返回的 Token 无效 |
| `DOWNSTREAM_SERVICE_FAILED` | 502 | Mistake/Doctheca/Quaestura 调用失败 |
