# 错误处理规范

> 协议策略（ADR-003）：homework 目标态为 **WebAPI-Only**。以下"gRPC 状态码"章节描述存量 gRPC RPC（迁移窗口期保留章节）；**新 API 不使用 gRPC，改用 HTTP 状态码 + problem-details**（参见 §新 API 错误处理）。禁止在新 API 中引用 gRPC 状态码。

## 新 API 错误处理（HTTP）

新 HTTP 端点（含 NormalHttpEndpoints / PeriodicCheckInEndpoints / 所有未来功能）遵循
02-SPEC §3 定义的细粒度错误码表：

| HTTP | errorCode | 触发场景 |
|------|-----------|---------|
| `400 Bad Request` | `HOMEWORK_STUDENT_IDS_REQUIRED` | 创建时 student_id(s) 为空 |
| `400 Bad Request` | `HOMEWORK_INVALID_SUBJECT` | subject 越界（<0 或 >9）|
| `400 Bad Request` | `HOMEWORK_INVALID_GRADE` | grade 越界（<0 或 >12）|
| `400 Bad Request` | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | 提交时 image+备注同时为空 |
| `400 Bad Request` | `HOMEWORK_INVALID_PERIOD_DAYS` | periodDays <= 0 |
| `400 Bad Request` | `HOMEWORK_INVALID_WINDOW_DAYS` | windowDays < periodDays |
| `400 Bad Request` | `HOMEWORK_NOT_PERIODIC` | DailySubmit 作业类型不是 PeriodicCheckIn |
| `400 Bad Request` | `HOMEWORK_INVALID_DATE` | DailySubmit 日期格式错误 |
| `400 Bad Request` | `HOMEWORK_VALIDATION_ERROR` | 其他参数校验失败（DomainService 抛 HomeworkValidationException 兜底）|
| `403 Forbidden` | `HOMEWORK_NOT_OWNER` | 非本人操作自己的作业 |
| `403 Forbidden` | `HOMEWORK_FORBIDDEN` | 学生不能 review / 教师不能 submit 他人 |
| `404 Not Found` | `HOMEWORK_NOT_FOUND` | 作业不存在 |
| `404 Not Found` | `HOMEWORK_DETAIL_NOT_FOUND` | 作业无 detail |
| `409 Conflict` | `HOMEWORK_ALREADY_REVIEWED` | 已批阅的作业重复提交 |
| `500 Internal Server Error` | `HOMEWORK_INTERNAL` | 数据库异常等内部错误 |

> 统一响应信封 helper：`HomeworkHttpResponse`（`Ok` / `BadRequest` / `Forbidden` / `NotFound` /
> `Conflict` / `Internal`）。NormalHttpEndpoints 全部 9 端点已接入。
> PeriodicCheckInEndpoints 保持迁移窗口期实现（兜底 `HOMEWORK_VALIDATION_ERROR`），
> 后续 task 统一收敛。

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
