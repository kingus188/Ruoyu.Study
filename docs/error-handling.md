# 统一错误处理规范

## 1. 概述

本文档定义 Ruoyu.Study 系统中 REST API 和 gRPC 服务的统一错误处理规范。当前系统中各服务已存在错误处理实践，但格式和模式不统一，本规范旨在标准化这些实践。

### 1.1 当前问题

通过代码审查，发现以下不一致之处：

- **REST API 响应格式不统一**：部分控制器使用匿名对象 `new { success = false, message = "..." }`，部分使用强类型模型（如 `MistakeListResponse`），admin_portal 使用 `ErrorResponse` record
- **HTTP 状态码使用不一致**：业务逻辑错误有时返回 `200 OK` + `success: false`，有时返回 `4xx/5xx`；gRPC `NotFound` 错误被部分控制器转换为 `200 OK` + `success: false`，部分转换为 `502 BadGateway`
- **gRPC 错误信息语言混用**：Mistake 服务使用中文错误信息（"错题条目不存在"），Student 服务使用英文（"Student not found"）
- **前端错误处理分散**：admin_portal 为每个 API 服务单独实现 `getXxxErrorMessage()` 函数，user_portal 使用原生 fetch 手动解析

### 1.2 适用范围

- `teacher_portal/backend` - 教师门户 REST API
- `user_portal/backend` - 用户门户 REST API
- `admin_portal/backend` - 管理门户 REST API
- `backend/ruoyu.student` - 学生 gRPC 服务
- `backend/ruoyu.mistake` - 错题 gRPC 服务
- `backend/ruoyu.homework` - 作业 gRPC 服务
- `backend/ruoyu.questionBank` - 题库 gRPC 服务
- `backend/ruoyu.vocabulary` - 词汇 gRPC 服务
- `backend/QuantumZhou.Identity` - 身份认证 gRPC 服务

---

## 2. REST API 错误响应格式

### 2.1 统一错误响应结构

所有 REST API 在返回错误时，必须使用以下 JSON 结构：

```json
{
  "success": false,
  "message": "人类可读的错误描述",
  "errorCode": "MACHINE_READABLE_CODE",
  "details": {}
}
```

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `success` | boolean | 是 | 固定为 `false`，表示请求失败 |
| `message` | string | 是 | 人类可读的错误描述，面向终端用户，使用中文 |
| `errorCode` | string | 是 | 机器可读的错误代码，大写下划线格式，供前端逻辑判断 |
| `details` | object | 否 | 附加错误详情，如验证错误的字段列表 |

### 2.2 统一成功响应结构

成功响应也应包含 `success` 字段，保持一致性：

```json
{
  "success": true,
  "data": {},
  "message": ""
}
```

分页响应：

```json
{
  "success": true,
  "data": [],
  "total": 100,
  "page": 1,
  "pageSize": 10,
  "totalPages": 10
}
```

### 2.3 C# 实现参考

定义统一的 `ApiResponse` 和 `ApiErrorResponse` 模型，替换当前分散的匿名对象和各类 Response 模型：

```csharp
public class ApiResponse<T>
{
    public bool Success { get; set; } = true;
    public T? Data { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ApiErrorResponse
{
    public bool Success => false;
    public string Message { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public object? Details { get; set; }
}

public class ApiPagedResponse<T> : ApiResponse<List<T>>
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
```

### 2.4 迁移策略

当前代码中存在两种模式需要逐步统一：

**模式 A（当前常见）** - 业务错误返回 200 + success:false：

```csharp
// 当前：teacher_portal MistakeController
return Ok(new { success = false, message = "错题不存在" });
```

**模式 B（当前常见）** - gRPC 异常统一返回 502：

```csharp
// 当前：多个控制器
catch (RpcException ex)
{
    return StatusCode(StatusCodes.Status502BadGateway);
}
```

**目标模式** - 根据错误类型返回正确的 HTTP 状态码 + 统一响应体：

```csharp
// 目标：区分 gRPC 错误类型，映射为正确的 HTTP 状态码
catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
{
    return NotFound(new ApiErrorResponse
    {
        Message = "错题不存在",
        ErrorCode = "MISTAKE_ITEM_NOT_FOUND"
    });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    return BadRequest(new ApiErrorResponse
    {
        Message = ex.Status.Detail,
        ErrorCode = "INVALID_ARGUMENT"
    });
}
catch (RpcException ex)
{
    _logger.LogError(ex, "服务调用失败");
    return StatusCode(502, new ApiErrorResponse
    {
        Message = "服务暂不可用，请稍后重试",
        ErrorCode = "SERVICE_UNAVAILABLE"
    });
}
```

---

## 3. HTTP 状态码规范

### 3.1 状态码使用规则

| 状态码 | 含义 | 使用场景 | 示例 |
|--------|------|----------|------|
| `200` | 成功 | 请求成功处理 | 查询列表、获取详情 |
| `400` | 请求无效 | 参数验证失败、格式错误 | 缺少必填字段、ID 格式无效 |
| `401` | 未认证 | 未提供或无效的认证凭据 | Token 过期、未登录 |
| `403` | 禁止访问 | 已认证但无权限 | 非教师角色访问教师接口 |
| `404` | 资源不存在 | 请求的资源未找到 | 学生不存在、错题不存在 |
| `409` | 冲突 | 资源状态冲突 | 重复审核、已存在的记录 |
| `422` | 无法处理 | 业务规则验证失败 | 审核状态不允许该操作 |
| `429` | 请求过多 | 频率限制 | Identity 服务的限流 |
| `500` | 服务器内部错误 | 未预期的服务端异常 | 未捕获的异常 |
| `502` | 网关错误 | 下游 gRPC 服务不可用 | Student/Mistake 服务宕机 |

### 3.2 gRPC 状态码到 HTTP 状态码的映射

REST API 控制器在捕获 `RpcException` 时，必须根据 gRPC 状态码映射为对应的 HTTP 状态码：

| gRPC StatusCode | HTTP Status Code | 说明 |
|-----------------|------------------|------|
| `InvalidArgument` | `400` | 参数验证失败 |
| `Unauthenticated` | `401` | 认证失败 |
| `PermissionDenied` | `403` | 权限不足 |
| `NotFound` | `404` | 资源不存在 |
| `AlreadyExists` | `409` | 资源已存在 |
| `FailedPrecondition` | `422` | 业务前置条件不满足 |
| `ResourceExhausted` | `429` | 资源耗尽/限流 |
| `Internal` | `500` | 服务内部错误 |
| `Unavailable` | `502` | 服务不可用 |
| 其他 | `500` | 未知错误 |

### 3.3 禁止的做法

1. **禁止将业务错误伪装为 200**：不要用 `200 OK` + `success: false` 代替正确的 4xx 状态码。业务逻辑错误（如资源不存在、参数无效）应返回对应的状态码
2. **禁止将所有 gRPC 异常统一返回 502**：当前多个控制器将所有 `RpcException` 统一返回 `502 BadGateway`，这掩盖了实际的错误类型。应根据 gRPC 状态码进行区分映射
3. **禁止在错误响应中暴露内部实现细节**：如数据库异常信息、堆栈跟踪、内部服务地址等

---

## 4. gRPC 错误处理规范

### 4.1 状态码使用规则

gRPC 服务实现中必须使用标准的状态码，不得自定义状态码：

| StatusCode | 使用场景 | 示例 |
|------------|----------|------|
| `InvalidArgument` | 请求参数验证失败 | ID 格式无效、必填字段为空、数值超出范围 |
| `NotFound` | 请求的资源不存在 | 学生不存在、错题不存在、上传记录不存在 |
| `AlreadyExists` | 资源已存在（创建时冲突） | 重复提交 |
| `FailedPrecondition` | 业务前置条件不满足 | 审核非待审核状态的错题 |
| `PermissionDenied` | 权限不足 | 越权访问其他教师的数据 |
| `Unauthenticated` | 认证失败 | Token 无效或过期 |
| `ResourceExhausted` | 资源限制 | 限流、配额耗尽 |
| `Internal` | 服务内部错误 | 数据库异常、未预期的错误 |
| `Unavailable` | 服务不可用 | 依赖服务宕机 |

### 4.2 错误信息规范

1. **面向调用方**：gRPC 错误信息是面向服务间调用的，应使用中文，因为调用方（REST API 控制器）需要将信息展示给终端用户
2. **简洁明确**：错误信息应直接说明问题，不要包含技术细节
3. **一致性**：同一类错误在各服务中使用相同的措辞

当前代码中的不一致示例（需要统一）：

```
// Mistake 服务（中文）
throw new RpcException(new Status(StatusCode.NotFound, "错题条目不存在"));

// Student 服务（英文）
throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

// Homework 服务（中文）
throw new RpcException(new Status(StatusCode.NotFound, "Homework not found"));
```

统一为中文：

```
throw new RpcException(new Status(StatusCode.NotFound, "学生不存在"));
throw new RpcException(new Status(StatusCode.NotFound, "错题条目不存在"));
throw new RpcException(new Status(StatusCode.NotFound, "作业不存在"));
```

### 4.3 参数验证

参数验证应在 gRPC 服务方法入口处进行，尽早返回错误：

```csharp
public override async Task<StudentDto> GetStudent(GetStudentRequest request, ServerCallContext context)
{
    if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
        throw new RpcException(new Status(StatusCode.InvalidArgument, "学生ID格式无效"));

    var model = await _profileService.GetByIdAsync(studentId);
    if (model == null)
        throw new RpcException(new Status(StatusCode.NotFound, "学生不存在"));

    return ToDto(model);
}
```

### 4.4 全局异常拦截器

各 gRPC 服务应注册全局异常拦截器，确保未捕获的异常不会泄露内部信息。当前系统中已有两种实现：

**Identity 服务的 `ExceptionHandlingInterceptor`**（推荐模式）：

```csharp
public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
    TRequest request, ServerCallContext context,
    UnaryServerMethod<TRequest, TResponse> continuation)
{
    try
    {
        return await continuation(request, context);
    }
    catch (RpcException) { throw; }
    catch (ArgumentException ex)
    {
        throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
    }
    catch (InvalidOperationException ex)
    {
        throw new RpcException(new Status(StatusCode.FailedPrecondition, ex.Message));
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Unhandled exception occurred");
        throw new RpcException(new Status(StatusCode.Internal, "服务器内部错误，请联系管理员"));
    }
}
```

**QuestionBank 服务的 `GrpcExceptionInterceptor`**（简化版）：

```csharp
catch (RpcException) { throw; }
catch (Exception ex)
{
    _logger.LogError(ex, "gRPC 方法 {Method} 执行时发生未处理异常", context.Method);
    throw new RpcException(new Status(StatusCode.Internal, "服务器内部错误，请联系管理员"));
}
```

**规范要求**：

- 所有 gRPC 服务必须注册全局异常拦截器
- `RpcException` 直接重新抛出，不做包装
- 领域异常（如 `MistakeValidationException`）应映射为 `InvalidArgument` 或 `FailedPrecondition`
- 其他未捕获异常统一返回 `Internal`，错误信息脱敏，不暴露内部细节

### 4.5 领域异常映射

当前 Mistake 服务使用 `MistakeValidationException` 表示业务规则验证失败。各服务应定义自己的领域异常，并在服务实现层或拦截器中映射为 gRPC 状态码：

| 领域异常类型 | gRPC StatusCode | 说明 |
|-------------|-----------------|------|
| `ValidationException` | `InvalidArgument` | 参数格式/范围验证失败 |
| `BusinessRuleException` | `FailedPrecondition` | 业务规则不满足（如审核已处理的错题） |
| `DuplicateException` | `AlreadyExists` | 资源重复 |
| `NotFoundException` | `NotFound` | 资源不存在 |

### 4.6 FluentValidation 集成

QuestionBank 服务已实现 `GrpcValidationInterceptor`，自动执行 FluentValidation 验证。其他服务如需引入验证，应复用此模式：

```csharp
public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
    TRequest request, ServerCallContext context,
    UnaryServerMethod<TRequest, TResponse> continuation)
{
    var validator = scope.ServiceProvider.GetService(validatorType) as IValidator;
    if (validator != null)
    {
        var validationResult = await validator.ValidateAsync(validationContext);
        if (!validationResult.IsValid)
        {
            var errors = string.Join("; ", validationResult.Errors.Select(e => e.ErrorMessage));
            throw new RpcException(new Status(StatusCode.InvalidArgument, errors));
        }
    }
    return await continuation(request, context);
}
```

---

## 5. 错误代码表

### 5.1 通用错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `INVALID_ARGUMENT` | 400 | 请求参数无效 |
| `VALIDATION_FAILED` | 400 | 请求验证失败（多字段） |
| `UNAUTHORIZED` | 401 | 未认证 |
| `TOKEN_EXPIRED` | 401 | Token 已过期 |
| `FORBIDDEN` | 403 | 无权限访问 |
| `NOT_FOUND` | 404 | 资源不存在 |
| `CONFLICT` | 409 | 资源冲突 |
| `SERVICE_UNAVAILABLE` | 502 | 下游服务不可用 |
| `INTERNAL_ERROR` | 500 | 服务器内部错误 |

### 5.2 学生模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `STUDENT_NOT_FOUND` | 404 | 学生不存在 |
| `STUDENT_ID_INVALID` | 400 | 学生ID格式无效 |
| `STUDENT_NAME_REQUIRED` | 400 | 学生姓名为必填项 |
| `GRADE_INVALID` | 400 | 年级值无效（有效范围 1-12） |
| `STUDENT_ACCOUNT_LINK_FAILED` | 422 | 学生账号关联失败 |
| `STUDENT_ACCOUNT_ALREADY_LINKED` | 409 | 账号已关联该学生 |
| `STUDENT_MUST_HAVE_ACCOUNT` | 422 | 学生至少需要一个关联账号 |
| `UPLOAD_RECORD_NOT_FOUND` | 404 | 上传记录不存在 |
| `DUPLICATE_UPLOAD` | 409 | 重复上传（图片指纹已存在） |
| `IMAGE_INDEX_INVALID` | 400 | 图片索引无效 |

### 5.3 错题模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `MISTAKE_ITEM_NOT_FOUND` | 404 | 错题条目不存在 |
| `MISTAKE_REVIEW_ALREADY_PROCESSED` | 422 | 错题已被审核，不可重复操作 |
| `MISTAKE_REVIEW_STATUS_INVALID` | 400 | 审核结果只能是确认或驳回 |
| `SUBJECT_INVALID` | 400 | 学科值无效（有效范围 1-9） |
| `MISTAKE_IMAGES_REQUIRED` | 400 | 至少需要提供一张图片 |
| `SOURCE_UPLOAD_ID_REQUIRED` | 400 | 上传记录ID为必填项 |
| `STUDENT_ID_REQUIRED` | 400 | 学生ID为必填项 |

### 5.4 作业模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `HOMEWORK_NOT_FOUND` | 404 | 作业不存在 |
| `HOMEWORK_CONTENT_REQUIRED` | 400 | 作业图片和备注不能同时为空 |
| `HOMEWORK_ID_REQUIRED` | 400 | 作业ID为必填项 |

### 5.5 题库模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `QUESTION_NOT_FOUND` | 404 | 题目不存在 |
| `KNOWLEDGE_NOT_FOUND` | 404 | 知识点不存在 |
| `USER_ID_REQUIRED` | 400 | 用户ID为必填项 |

### 5.6 身份认证模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `AUTH_SMS_CODE_INVALID` | 400 | 验证码无效 |
| `AUTH_PHONE_REQUIRED` | 400 | 手机号为必填项 |
| `AUTH_TOKEN_REFRESH_FAILED` | 401 | Token 刷新失败 |
| `AUTH_TEACHER_ROLE_REQUIRED` | 403 | 需要教师角色 |
| `AUTH_RATE_LIMITED` | 429 | 请求频率超限 |

### 5.7 VL 视觉分析模块错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|---------|------------|------|
| `VL_ANALYSIS_FAILED` | 500 | 视觉分析服务调用失败 |
| `VL_CLASSIFICATION_FAILED` | 500 | 图片分类失败 |
| `VL_SERVICE_UNAVAILABLE` | 502 | 视觉分析服务不可用 |

### 5.8 错误代码命名规范

- 使用大写字母 + 下划线格式（`UPPER_SNAKE_CASE`）
- 格式：`{模块}_{实体}_{错误类型}`
- 模块前缀：`STUDENT_`、`MISTAKE_`、`HOMEWORK_`、`QUESTION_`、`AUTH_`、`VL_`
- 错误类型后缀：`_NOT_FOUND`、`_INVALID`、`_REQUIRED`、`_FAILED`、`_ALREADY_PROCESSED`

---

## 6. 日志规范

### 6.1 日志级别

| 级别 | 使用场景 | 示例 |
|------|----------|------|
| `LogError` | 未预期的异常，需要关注和修复 | 数据库连接失败、未捕获的异常 |
| `LogWarning` | 预期内的失败，不影响系统稳定性 | gRPC 调用 NotFound、参数验证失败、服务降级 |
| `LogInformation` | 业务事件，用于追踪业务流程 | 审核完成、上传分发成功、用户登录 |
| `LogDebug` | 调试信息，生产环境通常关闭 | 健康检查失败详情、请求参数 |

### 6.2 结构化日志

使用结构化日志占位符，不要使用字符串插值：

```csharp
// 正确
_logger.LogError(ex, "获取错题详情失败, Id: {Id}", id);
_logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", userId);

// 错误 - 字符串插值无法被日志系统正确索引
_logger.LogError(ex, $"获取错题详情失败, Id: {id}");
```

### 6.3 日志内容规范

1. **包含上下文信息**：记录足以定位问题的关键标识，如实体 ID、用户 ID
2. **脱敏处理**：不记录密码、Token、手机号完整内容等敏感信息
3. **异常对象必须传入**：使用 `LogError(ex, ...)` 而非 `LogError(ex.Message, ...)`，确保堆栈跟踪被记录

### 6.4 gRPC 异常日志规范

```csharp
// RpcException 应记录状态码和详情
catch (RpcException ex)
{
    _logger.LogError(ex, "服务调用失败, Method: {Method}, StatusCode: {StatusCode}",
        "GetMistakeItem", ex.StatusCode);
}

// 预期内的 NotFound 使用 Warning 级别
catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
{
    _logger.LogWarning(ex, "资源不存在, Id: {Id}", id);
}
```

### 6.5 关联 ID（Correlation ID）

建议在请求链路中传递关联 ID，便于跨服务追踪问题：

- REST API 入口生成 `X-Correlation-Id` 请求头
- 转发 gRPC 调用时通过 metadata 传递
- 日志中包含关联 ID：`_logger.LogError("请求处理失败, CorrelationId: {CorrelationId}", correlationId)`

---

## 7. 前端错误处理

### 7.1 当前状态

当前前端错误处理分散在多个位置：

- **admin_portal**：每个 API 服务文件单独实现 `getXxxErrorMessage()` 函数（`getStudentErrorMessage`、`getTeacherPortalErrorMessage`、`getIdentityErrorMessage`），使用 axios
- **user_portal**：使用原生 `fetch`，手动解析 `response.json()` 后检查 `data.success`
- **teacher_portal**：使用原生 `fetch`，类似 user_portal 的模式

### 7.2 统一错误处理函数

各前端应用应实现统一的错误处理工具函数：

```typescript
interface ApiError {
  success: false
  message: string
  errorCode: string
  details?: Record<string, unknown>
}

function getApiErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as ApiError | undefined
    if (data?.message) {
      return data.message
    }
    switch (error.response?.status) {
      case 401: return '登录状态无效，请重新登录'
      case 403: return '没有访问权限'
      case 404: return '请求的资源不存在'
      case 502: return '服务暂不可用，请稍后重试'
      default: return error.message
    }
  }
  if (error instanceof Error) {
    return error.message
  }
  return '未知错误'
}
```

### 7.3 错误代码处理

前端应根据 `errorCode` 进行特定的业务逻辑处理，而非依赖 `message` 文本匹配：

```typescript
function handleApiError(error: ApiError) {
  switch (error.errorCode) {
    case 'TOKEN_EXPIRED':
      redirectToLogin()
      break
    case 'MISTAKE_REVIEW_ALREADY_PROCESSED':
      refreshList()
      break
    case 'DUPLICATE_UPLOAD':
      showDuplicateWarning(error.details)
      break
    default:
      showErrorMessage(error.message)
  }
}
```

### 7.4 HTTP 客户端拦截器

建议使用 axios 拦截器统一处理错误响应：

```typescript
const client = axios.create()

client.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.status === 401) {
      clearAuthState()
      redirectToLogin()
    }
    return Promise.reject(error)
  }
)
```

### 7.5 user_portal fetch 模式改进

当前 user_portal 使用原生 `fetch`，错误处理较为原始。建议封装统一的请求工具：

```typescript
// 当前模式（不推荐）
try {
  const response = await fetch('/api/mistake/list')
  const data = await response.json()
  if (!data.success) {
    throw new Error(data.message || '查询失败')
  }
} catch {
  throw new Error('网络连接异常')
}

// 推荐模式
async function apiRequest<T>(url: string, options?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(url, options)
  } catch {
    throw new Error('网络连接异常，请检查网络后重试')
  }

  if (response.status === 401) {
    clearAuthState()
    throw new Error('登录已过期，请重新登录')
  }

  const data = await response.json()
  if (!data.success) {
    const error = new Error(data.message || '请求失败') as Error & { errorCode: string }
    error.errorCode = data.errorCode || 'UNKNOWN'
    throw error
  }

  return data as T
}
```

---

## 8. 迁移计划

### 8.1 优先级

1. **P0 - 定义统一模型**：在各 portal 后端项目中创建 `ApiResponse<T>` 和 `ApiErrorResponse` 模型
2. **P1 - gRPC 错误信息统一**：将 Student 服务的英文错误信息改为中文
3. **P2 - 控制器错误映射**：逐步替换控制器中的 `catch (RpcException) => 502` 为按状态码映射
4. **P3 - 前端统一**：合并各 `getXxxErrorMessage()` 为统一函数，引入 `errorCode` 处理
5. **P4 - 关联 ID**：引入 Correlation ID 跨服务追踪

### 8.2 兼容性

- 新接口必须遵循本规范
- 现有接口在迭代中逐步迁移，不要求一次性全部修改
- 迁移期间，前端应同时兼容旧格式（`success: false` + `message`）和新格式（`success: false` + `message` + `errorCode`）
