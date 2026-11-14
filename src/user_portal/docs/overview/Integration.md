# 集成矩阵 (Integration)

## 集成总表

| 编号 | 外部系统 | 接口 | 方向 | 类型 | 用途 |
|------|----------|------|------|------|------|
| INT-01 | Identity Service | `POST /api/auth/token` (`grantType=password/sms`) | 出 | HTTP | 密码/短信认证；[学生端认证](../modules/Auth/Login.md)及其共享合同定义应用头与失败语义 |
| INT-02 | Student Service (Management) | `IStudentHttpClient.GetStudentsByIdentityAccountIdAsync` | 出 | HTTP | 按认证账户 ID 查询关联学生，经共享 StudentInfoFetcher 映射和降级 |
| INT-03 | Student Service (Management) | `StudentManagementGrpcService.SetDefaultStudent` | 出 | gRPC | 设置默认学生 |
| INT-04 | Student Service (Learning) | `StudentLearningGrpcService.UploadImagesByPaths` | 出 | gRPC | 提交图片上传 |
| INT-05 | Student Service (Learning) | `StudentLearningGrpcService.CheckImagesExist` | 出 | gRPC | 图片查重 |
| INT-06 | Student Service (Learning) | `StudentLearningGrpcService.GetUploadRecords` | 出 | gRPC | 查询上传记录列表 |
| INT-07 | Student Service (Learning) | `StudentLearningGrpcService.GetUploadRecord` | 出 | gRPC | 查询上传记录详情 |
| INT-08 | Student Service (Learning) | `StudentLearningGrpcService.DeleteUploadRecord` | 出 | gRPC | 删除上传记录 |
| INT-09 | Student Service (Learning) | `StudentLearningGrpcService.RemoveImageFromRecord` | 出 | gRPC | 从记录中删除单张图片 |
| INT-10 | Student Service (Learning) | `StudentLearningGrpcService.AppendImagesToRecord` | 出 | gRPC | 追加图片到记录 |
| INT-11 | Mistake Service | `MistakeGrpcService.GetMistakeItemList` | 出 | gRPC | 查询错题列表 |
| INT-12 | Mistake Service | `MistakeGrpcService.GetMistakeItem` | 出 | gRPC | 查询错题详情 |
| INT-13 | Mistake Service | `MistakeGrpcService.DeleteMistakeItem` | 出 | gRPC | 删除错题 |
| INT-14 | Teacher Portal | `GET /api/auth/check-teacher` | 出 | HTTP | 检查教师身份 |
| INT-15 | Student Service (Learning) | `StudentLearningGrpcService.StageImage` | 出 | gRPC | 图片暂存上传（staging） |
| INT-16 | Student Service (Learning) | `StudentLearningGrpcService.GetPresignedUrl` | 出 | gRPC | 获取 uploads/ 路径图片预签名 URL |
| INT-17 | Mistake Service | `MistakeGrpcService.GetPresignedUrl` | 出 | gRPC | 获取 mistakes/ 路径图片预签名 URL |
| INT-18 | Vue 3 Frontend | 所有 REST API | 入 | HTTP | 前端请求入口 |
| INT-19 | Homework Service | `GET/POST /api/homework`、`/api/student/homework/*` | 出 | HTTP | 学生作业清单/详情/提交/打卡签到（经 BFF 同源访问，BFF 承担鉴权不透传 JWT → homework:5009）|
| INT-20 | Student Service (Management) | `GET/POST /api/students`、`GET/PUT/DELETE /api/students/{id}`、`GET /api/students/{id}/accounts`、`POST/DELETE /api/students/{id}/accounts/{accountId}`、`GET/PUT /api/students/{id}/subjects`、`GET /api/subjects/available` | 出 | HTTP | 管理端学生档案、Account Mapping 与 Open Subjects（[管理端](../modules/AdminConsole.md)，ADR-0030） |
| INT-21 | Identity gateway | `GET /api/gateway/users/search`、`POST /api/gateway/users/batch`（`X-Admin-AppId` / `X-Admin-AppSecret`，PD-004） | 出 | HTTP | 管理端搜索与读取 SignaCore 账户 |
| INT-22 | Student Service (Learning) | `GET /api/uploads`、`GET /api/students/{id}/uploads/{recordId}`、`POST …/reset-status`、`POST …/rotate`、`DELETE …/images/{index}` | 出 | HTTP | 管理端上传记录处理（ADR-0030） |
| INT-23 | Mistake Service | `POST /api/mistakes/upload` | Out | HTTP | The [administration console](../modules/AdminConsole.md) assigns upload images through Emenda with the Portal API key |
| INT-24 | Student Service (Learning) | `GET /api/login-quotes/random`；管理端 `GET/POST /api/login-quotes`、`PUT/DELETE /api/login-quotes/{id}`、`POST /api/login-quotes/generate` | 出 | HTTP | 学生登录页激励语与管理端轮换池（[Login Quotes](../../../services/ruoyu.student/docs/modules/LoginQuotes.md)） |

## Optional AI Tutor integration

The authenticated routes call only fixed paths on the configured trusted provider. The student page uses [student-scoped Agent integration](../Integration/AiTutorAgent.md#9-当前实现合同): BFF-verified background and ownership, AI Tutor saved conversations, SSE, execution query/stop/resume and versioned tutoring-memory maintenance. Models extract and select text memories; the BFF checks student authorization on every read/write. The provider is a private backend or source-restricted listener; the BFF has no database. Recognition/solve and retained stateless chat follow the [legacy adapter contract](../modules/AiTutor/JsonAdapter.md).

## 失败语义总结

| 场景 | 失败处理策略 | 降级行为 |
|------|-------------|---------|
| Identity Service 不可用（HTTP） | 捕获 HttpRequestException / 非 2xx，返回 502 Bad Gateway | 登录不可用 |
| Student Service 不可用 | 返回 502 Bad Gateway | 学生相关功能不可用 |
| Mistake Service 不可用 | 返回 502 Bad Gateway | 错题功能不可用 |
| Student Service 查询学生失败（登录时） | 共享 StudentInfoFetcher 记录去敏 Warning；取消传播 | 返回空学生列表和 `hasStudent: false`，登录仍成功 |
| Teacher Portal 不可用 | 捕获异常，记录 Warning 日志 | 返回 `isTeacher: false` |
| OSS 上传失败（StageImage gRPC） | 返回 400 Bad Request | 图片上传不可用 |
| OSS 读取失败（GetPresignedUrl gRPC） | 返回 302 重定向失败或 502 Bad Gateway | 图片显示失败 |
| 图片上传 gRPC 调用失败 | 清理已上传的 staging 文件，返回 502 | 避免孤立文件 |

## HTTP 客户端配置（Identity）

Identity 服务通过命名 HttpClient `IdentityService` 调用（定义在 `backend/Program.cs`）：

- BaseAddress: `IdentityService:Authority`（默认 `http://localhost:5002`）
- Timeout: 10s
- 请求头：`X-Admin-AppId` / `X-Admin-AppSecret`（来自 `IdentityService:AppId` / `IdentityService:AppSecret`，未配置时不发送，Identity 端网关验证可选）

## gRPC 连接配置

Student / Mistake gRPC 客户端共享以下配置（定义在 `backend/Program.cs`）：

- ConnectTimeout: 5s
- MaxConnectionsPerServer: 10
- PooledConnectionIdleTimeout: 2min
- PooledConnectionLifetime: 5min
- EnableMultipleHttp2Connections: true
- MaxRetryAttempts: 3
- Student Learning / Mistake 客户端额外: MaxSendMessageSize/MaxReceiveMessageSize = 100MB

> 注：Identity gRPC 客户端已在 Phase 1 移除，改为 HTTP 调用。详细配置见 `backend/Program.cs`。

## Homework BFF 透传配置

Homework 服务（5009）通过命名 HttpClient `HomeworkService` 调用（定义在 `backend/Program.cs`）：

- BaseAddress: `HomeworkService:Url`（本地开发默认 `http://localhost:5009`；部署值从 Consul `config/ruoyu/service-endpoints.json` 读取，跨主机时使用 Homework 宿主机的局域网 IP 和端口，例如 `http://192.168.100.10:5009`）
- 鉴权：BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒
- **不透传 JWT**：BFF 不转发用户 JWT 给 homework 服务；homework 服务**完全不配置 JWT 认证**（不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`），信任 BFF 做唯一鉴权边界
- studentId 由前端传：JWT 无 student_id claim，一个账号可关联多名学生，studentId 始终由前端 body/query 传递
- 路由：前端 `/api/homework`、`/api/student/homework`（BFF 同源）→ BFF `ForwardAsync` 的 path 必须含 `api/` 前缀（如 `api/homework`、`api/student/homework/{id}/calendar`）→ `HomeworkService:Url` 的 `/api/*` 路由

> Consul 配置在进程启动时加载。修改 `HomeworkService:Url` 后需要重启 User Portal API 才会生效。

## 请求体大小限制

| 配置 | 值 |
|------|-----|
| MultipartBodyLengthLimit | 20 MB |
| MaxRequestBodySize (Kestrel) | 20 MB |
| 单张图片上限（业务校验） | 15 MB |
