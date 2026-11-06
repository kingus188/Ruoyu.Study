# 集成矩阵 (Integration)

## 集成总表

| 编号 | 外部系统 | 接口 | 方向 | 类型 | 用途 |
|------|----------|------|------|------|------|
| INT-01 | Identity Service | POST /api/auth/token | 出 | HTTP | 密码/短信登录与原 SSO 令牌交换，详见 [Identity 集成](../Integration/IdentityService.md) |
| INT-02 | Identity Service | HTTP /api/gateway/users/search | 出 | HTTP | 搜索 Identity 用户 |
| INT-03 | Identity Service | HTTP /api/gateway/users/batch | 出 | HTTP | 批量获取用户信息 |
| INT-04 | Student Service | IStudentHttpClient.GetStudentsByIdentityAccountIdAsync | 出 | HTTP | 按认证 userId 获取教师关联的学生列表 |
| INT-05 | Student Service | StudentManagementGrpcService.SetDefaultStudent | 出 | gRPC | 设置默认学生 |
| INT-06 | Student Service | StudentLearningGrpcService.MarkUploadRecordAsReturned | 出 | gRPC | 退回后标记上传记录为已退回 |
| INT-07 | Student Service | StudentLearningGrpcService.RemoveImagesFromRecord | 出 | gRPC | 确认审核后从上传记录移除已处理图片 |
| INT-08 | Student Service | StudentLearningGrpcService.DeleteUploadRecordAfterReview | 出 | gRPC | 审核完成后删除上传记录 |
| INT-09 | Mistake Service | MistakeGrpcService.GetPendingReviewUploads | 出 | gRPC | 获取待审核上传记录列表 |
| INT-10 | Mistake Service | MistakeGrpcService.GetMistakeItemsByUpload | 出 | gRPC | 获取上传记录下的错题条目 |
| INT-11 | Mistake Service | MistakeGrpcService.GetMistakeItem | 出 | gRPC | 获取单条错题详情 |
| INT-12 | Mistake Service | MistakeGrpcService.GetMistakeItemList | 出 | gRPC | 获取学生错题列表 |
| INT-13 | Mistake Service | MistakeGrpcService.ReviewMistakeItem | 出 | gRPC | 审核错题条目（确认/退回） |
| INT-14 | Mistake Service | MistakeGrpcService.DeleteMistakeItem | 出 | gRPC | 删除错题条目 |
| INT-15 | Mistake Service | MistakeGrpcService.AddMistakeItem | 出 | gRPC | 添加错题条目 |
| INT-16 | Mistake Service | MistakeGrpcService.CompleteUploadReview | 出 | gRPC | 完成上传记录的审核 |
| INT-17 | Identity Service | POST /api/auth/callback | 入 | HTTP | Identity 回调验证教师角色 |
| INT-18 | Student Service (Learning) | StudentLearningGrpcService.GetPresignedUrl | 出 | gRPC | 获取非 mistakes/ 路径图片预签名 URL |
| INT-19 | Mistake Service | MistakeGrpcService.GetPresignedUrl | 出 | gRPC | 获取 mistakes/ 路径图片预签名 URL |
| INT-20 | Homework Service | POST /api/homework（创建通用作业）| 出 | HTTP | 教师给学生创建单次作业 |
| INT-21 | Homework Service | POST /api/homework/periodic（创建打卡任务）| 出 | HTTP | 教师给学生创建 N 天打卡任务（按学生数批量落 homework 行）|
| INT-22 | Homework Service | GET /api/homework/{id}/students-progress | 出 | HTTP | 查看打卡任务全部学生进度 |
| INT-23 | Homework Service | GET /api/admin/homework/{id}/student-calendar | 出 | HTTP | 查看单个学生的打卡日历与每日图片路径；BFF 注入 teacherId 并先校验学生归属 |
| INT-24 | Student Service | GET/POST/PUT /api/vocabulary/*（计划生命周期与词库转发）| 出 | HTTP | 词汇学习计划的建/改/结束/释放、计划查询与词书单元浏览（IKKT4Z；IKLY0R 起不再调用 adopt）|
| INT-25 | Homework Service | POST /api/admin/homework/vocabulary-plan（含 by-plan-ids、DELETE /api/homework/{id}）| 出 | HTTP | 背单词作业行的创建（operationId 幂等）、按计划查询与删除（撤销指派）|
| INT-26 | Mistake Service | `GET /api/mistakes`、`GET /api/mistakes/{id}`、`PUT /api/mistakes/{id}`（Bearer 为管理员自己的 SignaCore 访问令牌） | 出 | HTTP | 管理端错题查询与修正（[管理端](../modules/AdminConsole.md)，ADR-0030）；Mistake 的 `AdminAudience` 须列出教师门户管理端应用 |
| INT-27 | Student Service | `GET /api/students?name=`、`GET /api/students/{id}` | 出 | HTTP | 管理端学生筛选与姓名 |

> 注：INT-20~23 现经教师 BFF（5004）同源访问，BFF 承担鉴权不透传 JWT，body/query 原样转发 → homework:5009。详见下方 BFF 配置。
>
> INT-23 返回的是 OSS 图片路径，实际取图仍走 INT-18/INT-19 的预签名 URL（前端 `/api/image?path=...`）。

## 失败语义总结

| 场景 | 失败处理 |
|------|----------|
| Identity HTTP 调用失败（登录/Token 交换） | 返回 502 Bad Gateway |
| Student HTTP 调用失败（登录时获取学生列表） | 降级：返回登录成功但 HasStudent=false，不阻塞登录 |
| Student gRPC 调用失败（审核后清理） | 仅记录 Warning 日志，不阻塞审核主流程 |
| Mistake gRPC 调用失败（查询） | 返回 502 Bad Gateway |
| Mistake gRPC 调用失败（单条审核） | 记录为失败 ID，继续处理其余条目 |
| Identity HTTP 调用失败（搜索用户） | 降级：返回空列表 |
| OSS 读取失败（GetPresignedUrl gRPC） | 返回 502 Bad Gateway |

详细集成文档见 [Integration/](../Integration/README.md)。

## Homework BFF 透传配置

Homework 服务（5009）通过命名 HttpClient `HomeworkService` 调用（定义在 `backend/Program.cs`）：

- BaseAddress: `HomeworkService:Url`（本地开发默认 `http://localhost:5009`；部署值从 Consul `config/ruoyu/service-endpoints.json` 读取，跨主机时使用 Homework 宿主机的局域网 IP 和端口，例如 `http://192.168.100.10:5009`）
- 鉴权：BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒
- **不透传 JWT**：BFF 不转发用户 JWT 给 homework 服务；homework 服务**完全不配置 JWT 认证**（不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`），信任 BFF 做唯一鉴权边界
- teacherId 注入：BFF 从 JWT claims（`ClaimTypes.NameIdentifier` / `sub`）读取 teacherId，注入 periodic create 请求 body
- studentId 由前端传：JWT 无 student_id claim，家长可有多学生，studentId 始终由前端 body/query 传递
- 路由：前端 `/api/homework`、`/api/admin/homework`（BFF 同源）→ BFF `ForwardAsync` 的 path 必须含 `api/` 前缀（如 `api/homework`、`api/admin/homework/periodic`）→ `HomeworkService:Url` 的 `/api/*` 路由

> Consul 配置在进程启动时加载。修改 `HomeworkService:Url` 后需要重启 Teacher Portal API 才会生效。

## Vocabulary BFF 配置（IKKT4Z）

词汇学习计划端点经类型化 HttpClient `VocabularyPlanProxyService` 调用 Student 服务（定义在 `backend/Program.cs`）：

- BaseAddress: `StudentService:Url`（本地开发默认 `http://localhost:5005`，与 `IStudentHttpClient` 同源配置）
- 鉴权与 Homework BFF 相同：BFF 是唯一鉴权边界，不透传用户 JWT；教师身份、英语学科（SubjectConstants 3）与管辖学生在 `AdminVocabularyController` 校验后注入可信 teacherId/studentId
- 出站 JSON 由 BFF 重建（`HomeworkJsonParser` 规范化），Homework 侧背单词作业行复用 `HomeworkService` 命名 HttpClient
- 端点契约与编排语义详见 [modules/Vocabulary/TeacherVocabularyPlans.md](../modules/Vocabulary/TeacherVocabularyPlans.md)
