# 错误处理规范

> 协议策略（ADR-003）：homework 目标态为 **WebAPI-Only**。以下"gRPC 状态码"章节描述存量 gRPC RPC（迁移窗口期保留章节）；**新 API 不使用 gRPC，改用 HTTP 状态码 + problem-details**（参见 §新 API 错误处理）。禁止在新 API 中引用 gRPC 状态码。

## 新 API 错误处理（HTTP）

新 HTTP 端点（含 PeriodicCheckIn / 所有未来功能）遵循：

| HTTP | 使用场景 | 错误码 |
|------|----------|--------|
| `400 Bad Request` | 请求参数验证失败 | `HOMEWORK_INVALID_ARGUMENT` |
| `403 Forbidden` | 越权访问 | `HOMEWORK_PERMISSION_DENIED` |
| `404 Not Found` | 资源不存在 | `HOMEWORK_NOT_FOUND` |
| `409 Conflict` | 重复提交 / 业务冲突 | `HOMEWORK_ALREADY_EXISTS` |
| `422 Unprocessable Entity` | 业务前置条件不满足 | `HOMEWORK_PRECONDITION_FAILED` |
| `500 Internal Server Error` | 服务内部错误 | `HOMEWORK_INTERNAL` |

新 API 错误响应采用 problem-details 风格：

```json
{
  "success": false,
  "errorCode": "HOMEWORK_NOT_FOUND",
  "message": "作业不存在或已被删除"
}
```

## gRPC 状态码使用规则（deprecated，迁移窗口期保留）

gRPC 服务实现中必须使用标准的状态码，不得自定义状态码：

| StatusCode | 使用场景 | 示例 |
|------------|----------|------|
| `InvalidArgument` | 请求参数验证失败 | ID 格式无效、必填字段为空 |
| `NotFound` | 请求的资源不存在 | 学生不存在、错题不存在 |
| `AlreadyExists` | 资源已存在（创建时冲突） | 重复提交 |
| `FailedPrecondition` | 业务前置条件不满足 | 审核非待审核状态的错题 |
| `PermissionDenied` | 权限不足 | 越权访问 |
| `Unauthenticated` | 认证失败 | Token 无效或过期 |
| `ResourceExhausted` | 资源限制 | 限流、配额耗尽 |
| `Internal` | 服务内部错误 | 数据库异常、未预期的错误 |
| `Unavailable` | 服务不可用 | 依赖服务宕机 |

## 错误信息规范

1. gRPC 错误信息使用中文，因为调用方（REST API 控制器）需要将信息展示给终端用户
2. 错误信息应简洁明确，不包含技术细节
3. 同一类错误在各服务中使用相同的措辞

## 全局异常拦截器

所有 gRPC 服务必须注册全局异常拦截器：

- `RpcException` 直接重新抛出，不做包装
- 领域异常映射为 `InvalidArgument` 或 `FailedPrecondition`
- 其他未捕获异常统一返回 `Internal`，错误信息脱敏

## 参数验证

参数验证应在 gRPC 服务方法入口处进行，尽早返回错误。

## 日志规范

- 使用结构化日志占位符，不要使用字符串插值
- 异常对象必须传入：使用 `LogError(ex, ...)` 而非 `LogError(ex.Message, ...)`
- RpcException 应记录状态码和详情
- 预期内的 NotFound 使用 Warning 级别
- 不记录密码、Token、手机号等敏感信息
