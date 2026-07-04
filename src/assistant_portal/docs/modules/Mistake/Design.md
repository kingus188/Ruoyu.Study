# Mistake BFF 共享库设计（助教侧视角）

> 共享库的端点清单、DTO、ISubjectResolver 接口等共享设计见 [ruoyu.common BFF 共享库文档](../../../../../services/ruoyu.common/docs/bff-shared/README.md)。本设计文档只记录助教侧特有设计与本轮修复方案。

## 背景

assistant_portal 需要实现：
1. 与学生相同的错题上传（复用 user_portal 的 ImageController + UploadRecordController → MistakeUploadBff.Shared）
2. 与教师相同的错题审核（复用 teacher_portal 的 MistakeController → MistakeReviewBff.Shared）
3. 与教师相同的错题查看（复用 teacher_portal 的 MistakeController → MistakeReviewBff.Shared）

共享库拆分原因、ISubjectResolver 接口、GrpcClients 项目等共享设计见 [common/docs/bff-shared/](../../../../../services/ruoyu.common/docs/bff-shared/README.md)。

## 助教侧 ISubjectResolver 实现

`AssistantSubjectResolver` 查询 `assistant_subjects` 表返回当前助教授权的科目列表：

```csharp
public class AssistantSubjectResolver : ISubjectResolver
{
    // 查 assistant_subjects 表，返回助教授权科目
    public List<int> GetSubjectIds(ClaimsPrincipal user) { ... }
}
```

与教师端 `TeacherSubjectResolver` 实现模式完全一致，仅数据源不同（`assistant_subjects` vs `teacher_subjects`）。

## 引用关系

| Portal | 引用共享库 | 自有 Controller |
|--------|-----------|----------------|
| teacher_portal | MistakeReviewBff.Shared | AuthController, TeacherController 等 |
| user_portal | MistakeUploadBff.Shared | MistakeController（学生端 list/get/delete）, AuthController |
| assistant_portal | MistakeReviewBff.Shared + MistakeUploadBff.Shared | AuthController（6 端点）, AdminController（13 端点）, EnumOptionsController |

## UT 策略

共享逻辑的 UT 在 common/test 下对应 Tests 项目中保留一份，各 Portal 不重复写共享逻辑 UT。详见 [UT 策略](../../../../../services/ruoyu.common/docs/bff-shared/UT-Strategy.md)。

### 助教侧本地 UT 范围

| 对象 | 端点数 | UT 状态 |
|------|--------|---------|
| AuthController | 6 | 本轮补全 |
| AdminController | 13 | 本轮补全 |
| AssistantSubjectResolver | 1 方法 | 本轮补全 |
| AssistantDbService | 14 方法 | 本轮补全 |
| EnumOptionsController | 1 | 本轮补全 |
| SmokeTests | 2 | 已有 |

### 助教侧 UT 实现细节

#### 测试基础设施文件

| 文件 | 职责 |
|------|------|
| `Tests/CustomWebApplicationFactory.cs` | 继承 `WebApplicationFactory<Program>`；用 Moq mock gRPC client（Student/Mistake）与 `IHttpClientFactory`（Identity）；注册 `TestAuthHandler` 替换 JwtBearer；通过环境变量设置 SQLite 临时数据库；暴露 `ResetDatabaseAsync` / `ResetMocks` 供测试间重置 |
| `Tests/TestBase.cs` | 实现 `IClassFixture<CustomWebApplicationFactory>` + `IAsyncLifetime`；提供 `GenerateJwtToken(userId, username, phone, roles)` 和 `SetupAuthenticatedClient(roles)`；每个测试前自动重置数据库与 mock |
| `Tests/TestAuthHandler.cs` | 解析 Bearer JWT 为 `ClaimsPrincipal`，绕过真实 JWKS 验证 |
| `Tests/GrpcMockHelper.cs` | 创建 `AsyncUnaryCall<T>` 辅助方法 |

#### 环境与配置

- 测试环境：`UseEnvironment("Testing")` 加载 `appsettings.Testing.json`（含 `Admin:ApiKey`、`IdentityService` 配置）
- 数据库：SQLite 临时文件，通过 `Environment.SetEnvironmentVariable("ConnectionStrings__Default", ...)` 覆盖。Program.cs 在 host 构建早期（`WebApplication.CreateBuilder`）捕获连接字符串，环境变量优先级高于 appsettings，故必须用环境变量而非 `ConfigureTestServices` 配置覆盖
- Admin ApiKey：`appsettings.Testing.json` 中 `"Admin": {"ApiKey": "test-assistant-admin-key-2026"}`，测试通过 `X-Admin-Key` header 传入
- 测试并行化：通过 `[assembly: CollectionBehavior(DisableTestParallelization = true)]` 禁用，避免进程级环境变量在不同 WebApplicationFactory 实例间竞争

#### 各对象测试要点

| 对象 | 测试要点 |
|------|---------|
| AuthController（6 端点） | mock Identity HTTP（send-sms-code / sms-login / sso）+ Student gRPC（sms-login / me）；`me` 需 JWT 认证；`check-assistant` 需 `X-Admin-Key`；`sso` 返回 HTML 内容（需检查 body） |
| AdminController（13 端点） | 全部需 `X-Admin-Key`；`identity-users` 搜索与 `grant-assistant` 调用 Identity HTTP（GET /api/gateway/users/search、POST /api/gateway/users/batch）；DB 增删改查覆盖参数校验（phone 11 位、subject 1-9）与边界 |
| AssistantSubjectResolver（1 方法） | 独立 `ServiceProvider` + SQLite 临时库直接测试，不依赖 WebApplicationFactory；覆盖 userId 空 / 无记录 / 有记录 |
| AssistantDbService（14 方法） | 独立 `ServiceProvider` + SQLite 临时库直接测试，每测试创建新实例；逐方法覆盖正常 / 边界 / 异常路径 |
| EnumOptionsController（1 端点） | 验证返回 4 个数组（uploadStatuses=5、grades=12、subjects=9、reviewStatuses=3），允许匿名访问 |

#### 依赖变更

- 新增 NuGet 包：`Moq` 4.20.70（mock gRPC client 与 `HttpMessageHandler`）
- 复用已有：xUnit 2.7.0、Microsoft.AspNetCore.Mvc.Testing 8.0.11、Microsoft.NET.Test.Sdk 17.9.0
- 不引入 FluentAssertions（使用 xUnit `Assert`）

#### 共享库 UT 边界

- 助教端 UT **不测试** MistakeReviewController / UploadRecordController / ImageUploadController（共享库 UT 在 `services/ruoyu.common/test/` 下维护）
- `SmokeTests.cs` 保持不变（2 个冒烟用例：Health 和 Root 端点）

#### 已修复事项

##### BUG-001：`AssistantDbService.GetAllAssistants()` 在 SQLite 下抛 `NotSupportedException`

- **发现时间**：本轮 UT 编写
- **发现位置**：`src/assistant_portal/backend/AssistantWebApi/Database/AssistantDbService.cs:48-51`
- **现象**：调用 `GetAllAssistants()` 时抛出 `System.NotSupportedException : SQLite does not support expressions of type 'DateTimeOffset' in ORDER BY clauses.`
- **根因**：`OrderByDescending(t => t.CreatedAt)` 中 `CreatedAt` 为 `DateTimeOffset`，SQLite EF Core 提供程序无法在 ORDER BY 子句中翻译 `DateTimeOffset` 类型（PostgreSQL 提供程序可正常翻译）
- **影响范围**：
  - 生产环境（PostgreSQL）：原代码正常工作
  - 测试环境（SQLite）：4 个测试用例失败
- **修复方案**（已执行）：采用方案 A，将 `OrderByDescending(t => t.CreatedAt)` 改为 `OrderByDescending(t => t.Id)`（自增主键，与创建时间倒序等价）。此修改对 PostgreSQL 行为无影响（Id 单调递增等价于 CreatedAt 倒序），且让 SQLite 测试环境可用。
- **修复提交后**：移除 4 个测试用例的 `Skip` 标记：
  - `AssistantDbServiceTests.GetAllAssistants_Empty_ReturnsEmptyList`
  - `AssistantDbServiceTests.GetAllAssistants_MultipleRecords_ReturnsByCreatedAtDesc`
  - `AdminControllerTests.GetAssistants_Empty_ReturnsEmptyList`
  - `AdminControllerTests.GetAssistants_WithAssistants_ReturnsList`

### 共享库 UT 范围（在 common/test 下）

| Tests 项目 | 覆盖范围 |
|-----------|---------|
| MistakeReviewBff.Shared.Tests | 11 个审核端点 |
| MistakeUploadBff.Shared.Tests | 11 个上传端点 |

## 文档策略

- 共享库的端点清单、设计、UT 策略在 [common/docs/bff-shared/](../../../../../services/ruoyu.common/docs/bff-shared/README.md) 记录一次
- 各 Portal 的 `docs/modules/Mistake/` 只记录 Portal 适配差异，引用 common 路径

## 本轮修复方案

### P0 BUG — AI 重分析 studentId 缺失

**根因**：助教端 `useAuth` 中 `selectedStudent` 恒为 null（助教不绑定单个学生），但 `ReviewDetail.vue` 和 `RecordDetail.vue` 中 AI 重分析调用使用 `selectedStudent.value?.id`，导致 `studentId` 不传，后端返回 400。

**修复点**：

1. `src/assistant_portal/frontend/src/components/ReviewDetail.vue`
   - 从 `useAuth()` 解构 `targetStudentId` 替代 `selectedStudent`
   - `handleReanalyze` 中 `params.append('studentId', targetStudentId.value)`

2. `src/assistant_portal/frontend/src/components/RecordDetail.vue`
   - 同上修复

**后端校验位置**：`MistakeReviewController.cs:671-674`（共享库，不修改）

### P1 功能缺失 — 列表查询未传 studentId

**根因**：`RecordList.vue` 中 `loadMistakeRecords` 使用 `selectedStudent.value?.id`（恒为 null），而后端 `GET /api/mistake/list` 强制要求 `studentId` 非空（否则返回 `Success=false, Message="缺少学生ID"`），导致错题本 tab 始终加载失败。

**说明**：`loadPendingItems` 调用的 `GET /api/mistake/pending-items` 是审核队列，后端不支持 studentId 参数（按授权科目过滤），无需修改。

**修复点**：`src/assistant_portal/frontend/src/components/RecordList.vue`
- `loadMistakeRecords`：`selectedStudent.value?.id` → `targetStudentId.value`
- 当 `targetStudentId` 为空时，显示提示"请先输入学生 ID"而非加载失败

### P1 功能缺失 — 上传记录管理 UI

**根因**：助教端仅接入 4 个图片上传端点，7 个上传记录管理端点完全未接入。`AppendImages.vue` 是孤儿组件。

**修复方案**：

1. **新建 `UploadRecordDetail.vue`**
   - 基于 user_portal 的 `RecordDetail.vue`（1263 行）
   - 改造点：
     - `const { apiFetch, selectedStudent } = useAuth()` → `const { apiFetch, targetStudentId } = useAuth()`
     - `handleResubmit` 中 `selectedStudent.value?.id` → `targetStudentId.value`
     - 移除 `isTask` 分支（助教端不需要任务详情）
     - 移除 `homeworkInfo` 分支（助教端不需要作业批改信息）
   - 保留：returned 状态下三按钮（删除此记录 / 再次提交 / 追加图片）
   - 保留：AppendImages 抽屉嵌入

2. **改造 `RecordList.vue`**
   - 在 `upload` 和 `pending` 之间插入 `uploads` tab
   - 新增 `loadUploadRecords`：GET `/api/pending/list?studentId={targetStudentId}`
   - 新增 `checkPendingStatuses`：POST `/api/pending/batch-status?studentId=...`
   - uploads tab 卡片点击 → 打开 `UploadRecordDetail`
   - 新增 ConfirmDialog 实例（删除记录/删除单图）
   - 处理 `images-appended` / `resubmitted` / `delete-record` / `delete-image` 事件

3. **激活 `AppendImages.vue`**
   - 被 `UploadRecordDetail.vue` import 引用

### 前端 targetStudentId 模式说明

助教端用 `targetStudentId`（string，手动输入文本框）替代学生端 `selectedStudent`（对象选择器）。所有需要 `studentId` 的端点调用必须使用 `targetStudentId.value`：

| 端点类别 | 调用组件 | studentId 来源 |
|---------|---------|---------------|
| 图片上传 | UploadZone.vue / AppendImages.vue | `targetStudentId.value` |
| 上传记录管理 | UploadRecordDetail.vue（新建） | `targetStudentId.value` |
| 重新分析 | ReviewDetail.vue / RecordDetail.vue | `targetStudentId.value` |
| 列表查询 | RecordList.vue（loadPendingItems / loadMistakeRecords） | `targetStudentId.value`（可选筛选） |

## E2E 测试环境接入

assistant_portal 接入到 `tests/integration/scripts/` 下的启动/停止/提交前检查脚本，与现有 7 个服务（MockS3, MockIdentity, Student, Mistake, UserPortal, TeacherPortal, AdminPortal）并存。

### 端口选择

| 服务 | 端口 | 说明 |
|------|------|------|
| AdminPortal | 5021 | 已占用（AdminApi__Port 配置） |
| AssistantPortal | **5022** | 避免与 AdminPortal 5021 冲突 |

assistant_portal 后端在 E2E 环境通过 `--urls "http://localhost:5022"` 指定端口（Program.cs 使用默认 Kestrel 配置，未硬绑定端口，`--urls` 参数生效；与 AdminPortal 的 ConfigureKestrel 硬绑定不同）。

### 启动依赖

| 依赖 | 端口 | 已在 start-all.sh 启动 |
|------|------|----------------------|
| MockIdentity（JWT 签发） | 5020 | ✅ |
| Student gRPC | 5005 | ✅ |
| Mistake gRPC | 5006 | ✅ |

不依赖 DocLibrary / QuestionBank（assistant_portal 后端不直接调用这两个服务）。

### start-all.sh 接入

- **启动顺序**：在 TeacherPortal（#6）之后、AdminPortal 之前插入，编号为 #7，原 AdminPortal 编号顺延为 #8。
- **环境变量**：`ASPNETCORE_ENVIRONMENT=Testing`（激活 appsettings.Testing.json 中的 SQLite 连接字符串 `Data Source=data/assistant.db`），`IdentityService__Authority="http://localhost:5020"`（指向 MockIdentity）。
- **SQLite 清理**：在 `SQLITE_DIRS` 加入 `src/assistant_portal/backend/AssistantWebApi/data`，在 `SQLITE_PATHS` 加入 `src/assistant_portal/backend/AssistantWebApi/data/assistant.db`。
- **端口检查**：`PORTS` 数组追加 5022。
- **健康检查**：`wait_for_health "http://localhost:5022/health" "AssistantPortal" 60`。
- **PID 文件**：`$PID_DIR/pid_assistant_portal`。
- **日志文件**：`$LOG_DIR/assistant_portal.log`。

### stop-all.sh 接入

在 `PID_FILES` 数组中、`pid_admin_portal` 之后加入 `$PID_DIR/pid_assistant_portal`。

### pre-commit.sh 接入（6 处列表追加）

| # | 列表 | 追加条目 |
|---|------|---------|
| 1 | `SOLUTIONS`（阶段 1 编译） | `src/assistant_portal/backend/AssistantPortal.sln`（在 `TeacherPortal.sln` 之后） |
| 2 | 前端编译循环（阶段 1.3） | `src/assistant_portal/frontend`（在 `src/teacher_portal/frontend` 之后） |
| 3 | `UNIT_TEST_PROJECTS`（阶段 2） | `src/assistant_portal/backend/Tests/AssistantWebApi.Tests.csproj`（在 `TeacherWebApi.Tests.csproj` 之后） |
| 4 | Dockerfile 语法检查列表（`--docker-check-only`） | `src/assistant_portal/backend/AssistantWebApi/Dockerfile`、`src/assistant_portal/frontend/Dockerfile` |
| 5 | `DOCKER_BUILD_SCRIPTS`（阶段 3.1 API 镜像） | `script/build-script/40-assistant-portal-api.build.sh` |
| 6 | `WEB_BUILD_SCRIPTS`（阶段 3.2 Web 镜像） | `script/build-script/41-assistant-portal-web.build.sh` |

注：Docker 构建脚本 `40-assistant-portal-api.build.sh` 和 `41-assistant-portal-web.build.sh` 已存在，无需创建。assistant_portal 无独立集成测试项目（仅 `Tests/SmokeTests.cs`，属单元测试范畴），因此不加入 `INTEGRATION_TEST_PROJECTS`。
