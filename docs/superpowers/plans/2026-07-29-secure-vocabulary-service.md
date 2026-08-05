# Secure Vocabulary Service Implementation Plan

> Historical plan: the service moved to [Lexarbor](https://github.com/philfanzhou/Lexarbor) on 2026-08-05. Paths and commands below describe the pre-extraction repository and are not current Ruoyu.Study instructions.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把 Vocabulary 完善为由 Identity 管理员认证保护、数据关系可靠、错误响应统一、题目生成无跨词书污染，并继续自包含部署的词汇管理服务。

**Architecture:** Vocabulary 后端代理 Identity 密码登录，把 Identity JWT 仅保存到同源 HttpOnly Cookie，并用 JWT Bearer/OIDC JWKS 与 `role=admin` 策略保护全部管理接口。领域层用明确异常和严格实体归属保证数据一致性，数据库以双外键和兼容历史脏数据的渐进约束兜底；Vue 前端只管理 Cookie 会话，不保存令牌。

**Tech Stack:** .NET 8、ASP.NET Core Minimal API、JWT Bearer、EF Core 8、Npgsql/PostgreSQL、xUnit、Moq、FluentAssertions、Vue 3.5、TypeScript、Element Plus、Axios、Vite。

## Global Constraints

- 先读并遵守 `PROJECT.md`、`.agent/rules/10-docs-routing.md`、`.agent/rules/coding-policy.md` 和 Vocabulary 正式文档。
- 实现代码之前先完成 Task 1 的正式文档更新。
- 目标框架保持 `net8.0`；NuGet 包只使用仓库已有的稳定版本。
- 不修改 Identity 管理员植入逻辑，不修改 Vocabulary 之外的业务实现。
- 不在前端、默认配置、日志或 HTTP 响应中暴露密码、JWT、Cookie、AppSecret、SQL 或连接字符串。
- 保持四个既有 `/api/*` 路径、请求字段和成功响应数据结构。
- 全部 `/admin/*` 管理能力只允许 `role=admin`，认证入口除外。
- 前端不新增 npm 依赖；使用现有 Vue、TypeScript、Element Plus、Axios、Vue Router 和 Vite。
- 保留并兼容其他任务已经产生的工作树改动；只修改本计划列出的 Vocabulary 文件和 `PROJECT.md` 的 Vocabulary 条目。
- 所有新增 C# 注释、日志和异常消息使用英文。

---

## File Structure

| 路径 | 职责 |
|------|------|
| `src/services/ruoyu.vocabulary/docs/` | Vocabulary 正式架构、数据库、部署、错误处理和测试事实 |
| `src/services/ruoyu.vocabulary/frontend/docs/frontend-spec.md` | Vocabulary 管理前端的第一事实源 |
| `src/Domain/Exceptions/*.cs` | 与 HTTP 无关的验证、未找到、冲突和业务条件异常 |
| `src/Domain/Models/VocabularyQuestion*.cs` | 题目和选项领域结果 |
| `src/Domain/Services/*.cs` | 规范化、写入一致性、词书生命周期和题目规则 |
| `src/Database/VocabularyDbContext.cs` | EF 模型、必填关系、双外键和删除行为 |
| `src/Database/DatabaseInitializer.cs` | 新数据库建表 SQL 与启动数据完整性诊断 |
| `src/Database/Repositories/Repositories.cs` | 数据库侧筛选、分页、幂等查找和同词书随机候选 |
| `src/Database/Migrations/*MeaningBookIntegrity*` | 历史数据兼容约束和模型快照 |
| `src/Service/VocabularyExceptionMiddleware.cs` | 统一异常到 HTTP 状态/信封映射 |
| `src/Service/VocabularyHttpEndpoints.cs` | 公开和管理端点参数校验及 DTO 映射 |
| `src/Host/Authentication/*.cs` | Identity 客户端、认证配置、Cookie 登录端点和 CSRF 防护 |
| `src/Host/Program.cs` | 认证、授权、中间件、静态文件、健康检查和 fallback 组装 |
| `src/Tests/*` | 领域、模型、认证和 HTTP 集成回归测试 |
| `frontend/src/services/*` | Cookie 会话、类型化 API 错误和 Axios 拦截器 |
| `frontend/src/views/LoginView.vue` | 管理员登录 |
| `frontend/src/views/ForbiddenView.vue` | 非管理员提示 |

---

### Task 1: Formal Documentation First

**Files:**
- Modify: `PROJECT.md`
- Modify: `src/services/ruoyu.vocabulary/docs/README.md`
- Create: `src/services/ruoyu.vocabulary/docs/database/README.md`
- Modify: `src/services/ruoyu.vocabulary/docs/development/README.md`
- Modify: `src/services/ruoyu.vocabulary/docs/development/Deployment.md`
- Modify: `src/services/ruoyu.vocabulary/docs/development/ErrorHandling.md`
- Modify: `src/services/ruoyu.vocabulary/docs/development/Testing.md`
- Create: `src/services/ruoyu.vocabulary/frontend/docs/frontend-spec.md`
- Delete: `src/services/ruoyu.vocabulary/docs/HumanReview.md`

**Interfaces:**
- Consumes: approved design in `docs/overview/SecureSelfContainedServiceDesign.md`
- Produces: authoritative deployment, database, frontend, error, permission, and test documentation that every implementation task follows

- [ ] **Step 1: Record the final route and configuration contract**

Update `Deployment.md` with this configuration table:

```markdown
| Key | Required for login | Default | Source |
|-----|--------------------|---------|--------|
| `IdentityService:Authority` | yes | `http://localhost:5002` | Consul/environment |
| `IdentityService:Issuer` | yes | `QuantumZhou.Identity` | configuration |
| `IdentityService:Audience` | yes | `QuantumZhou.microservices` | configuration |
| `IdentityService:AppId` | production yes | empty | secret environment |
| `IdentityService:AppSecret` | production yes | empty | secret environment |
| `AdminAuthentication:CookieName` | yes | `ruoyuVocabularyAdmin` | configuration |
| `AdminAuthentication:CookieSecure` | TLS yes | `false` | environment |
```

Document that the service still starts without AppId/AppSecret, while production login returns 503 until both are configured.

- [ ] **Step 2: Record database and deletion semantics**

Create `docs/database/README.md` with the exact relation:

```text
vocabulary_book (1) <-[RESTRICT]- vocabulary_meaning -[CASCADE]-> (1) vocabulary
```

Record required `book_id`, the `NOT VALID` compatibility path, startup anomaly counts, word normalization, idempotent meaning key, active-book public filtering, and “used book DELETE returns 409; disable with Status=false”.

- [ ] **Step 3: Record frontend and HTTP contracts**

Create `frontend/docs/frontend-spec.md` with:

```text
Routes: /login, /forbidden, /books, /import
Session endpoint: GET /admin/auth/session
Login endpoint: POST /admin/auth/login
Logout endpoint: POST /admin/auth/logout
Cookie writes: X-Requested-With: XMLHttpRequest
401 -> login; 403 -> forbidden; 400/404/409/422/500/502/503 -> typed page message
```

Update `ErrorHandling.md` and `Testing.md` to include the status matrix and the automated scenarios from the approved design.

- [ ] **Step 4: Correct repository facts and remove resolved audit state**

In `PROJECT.md`, change only Vocabulary facts:

```text
HTTP :20100 -> HTTP :5008
Vocabulary architecture node :20100 -> :5008
Port table 20100 -> 5008
Add Vocabulary -> Identity HTTP :5002 for login proxy and OIDC/JWKS validation
```

Delete `docs/HumanReview.md` because every retained item has already been explicitly resolved or rejected and no blank approval remains.

- [ ] **Step 5: Verify documentation before code**

Run:

```powershell
rg -n "20100" PROJECT.md src/services/ruoyu.vocabulary
rg -n "IdentityService:AppSecret|role=admin|409|422|NOT VALID|5008" src/services/ruoyu.vocabulary/docs src/services/ruoyu.vocabulary/frontend/docs
git diff --check -- PROJECT.md src/services/ruoyu.vocabulary/docs src/services/ruoyu.vocabulary/frontend/docs
```

Expected: no Vocabulary `20100` match; required facts are present; no whitespace errors in the scoped diff.

- [ ] **Step 6: Commit**

```powershell
git add -- PROJECT.md src/services/ruoyu.vocabulary/docs src/services/ruoyu.vocabulary/frontend/docs
git commit -m "docs: specify vocabulary security and integrity"
```

---

### Task 2: Typed Domain Errors and Safe HTTP Envelope

**Files:**
- Create: `src/services/ruoyu.vocabulary/src/Domain/Exceptions/DomainValidationException.cs`
- Create: `src/services/ruoyu.vocabulary/src/Domain/Exceptions/ResourceNotFoundException.cs`
- Create: `src/services/ruoyu.vocabulary/src/Domain/Exceptions/ConflictException.cs`
- Create: `src/services/ruoyu.vocabulary/src/Domain/Exceptions/BusinessRuleException.cs`
- Create: `src/services/ruoyu.vocabulary/src/Service/VocabularyExceptionMiddleware.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpResponse.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Host/Program.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/VocabularyExceptionMiddlewareTests.cs`

**Interfaces:**
- Produces: `DomainValidationException`, `ResourceNotFoundException`, `ConflictException`, `BusinessRuleException`
- Produces: `VocabularyExceptionMiddleware.InvokeAsync(HttpContext)`
- Produces: `VocabularyHttpResponse.Error(int statusCode, string message)`

- [ ] **Step 1: Write failing exception-mapping tests**

Add tests that invoke the middleware with a throwing `RequestDelegate`:

```csharp
[Theory]
[InlineData(typeof(DomainValidationException), 400)]
[InlineData(typeof(ResourceNotFoundException), 404)]
[InlineData(typeof(ConflictException), 409)]
[InlineData(typeof(BusinessRuleException), 422)]
public async Task InvokeAsync_KnownException_ReturnsExpectedEnvelope(Type exceptionType, int statusCode)
{
    var exception = (Exception)Activator.CreateInstance(exceptionType, "Public message.")!;
    var context = CreateContext();
    var middleware = new VocabularyExceptionMiddleware(
        _ => throw exception,
        Mock.Of<ILogger<VocabularyExceptionMiddleware>>());

    await middleware.InvokeAsync(context);

    context.Response.StatusCode.Should().Be(statusCode);
    (await ReadBodyAsync(context)).Should().Contain("\"success\":false")
        .And.Contain("Public message.");
}
```

Add a separate test whose next delegate throws `InvalidOperationException("Host=secret; SQL=select")`; assert status 500, generic message, and absence of both secret fragments.

- [ ] **Step 2: Run the focused test and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/Ruoyu.Study.Vocabulary.Service.Tests.csproj --configuration Release --filter VocabularyExceptionMiddlewareTests
```

Expected: compile failure because the exception types and middleware do not exist.

- [ ] **Step 3: Add one exception type per file**

Each exception is a sealed type with this shape:

```csharp
namespace Ruoyu.Study.Vocabulary.Domain.Exceptions;

public sealed class ResourceNotFoundException : Exception
{
    public ResourceNotFoundException(string message) : base(message)
    {
    }

    public ResourceNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
```

Use the same two constructors for the other three types.

- [ ] **Step 4: Implement the unified error writer and middleware**

Add to `VocabularyHttpResponse`:

```csharp
public static IResult Error(int statusCode, string message)
    => Results.Json(new { success = false, message }, statusCode: statusCode);

public static IResult Conflict(string message) => Error(StatusCodes.Status409Conflict, message);
public static IResult UnprocessableEntity(string message) => Error(StatusCodes.Status422UnprocessableEntity, message);
public static IResult Unauthorized(string message) => Error(StatusCodes.Status401Unauthorized, message);
public static IResult Forbidden(string message) => Error(StatusCodes.Status403Forbidden, message);
```

Implement middleware mapping:

```csharp
var (status, message, expected) = exception switch
{
    DomainValidationException ex => (400, ex.Message, true),
    BadHttpRequestException => (400, "The request is invalid.", true),
    ResourceNotFoundException ex => (404, ex.Message, true),
    ConflictException ex => (409, ex.Message, true),
    BusinessRuleException ex => (422, ex.Message, true),
    _ => (500, "An unexpected error occurred.", false)
};
```

Log expected 404 at Warning, other expected failures at Warning without secrets, and unexpected exceptions with `_logger.LogError(exception, "Unhandled Vocabulary request failure")`. Execute `VocabularyHttpResponse.Error(status, message)` against the context.

Register `app.UseMiddleware<VocabularyExceptionMiddleware>()` before endpoint execution.

- [ ] **Step 5: Run focused tests and verify GREEN**

Run the same filtered command.

Expected: all `VocabularyExceptionMiddlewareTests` pass and the 500 body contains no internal exception message.

- [ ] **Step 6: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Domain/Exceptions src/services/ruoyu.vocabulary/src/Service/VocabularyExceptionMiddleware.cs src/services/ruoyu.vocabulary/src/Service/VocabularyHttpResponse.cs src/services/ruoyu.vocabulary/src/Host/Program.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/VocabularyExceptionMiddlewareTests.cs
git commit -m "feat: add safe vocabulary error handling"
```

---

### Task 3: Meaning-to-Book Database Integrity and Diagnostics

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Database/Entities/VocabularyMeaningEntity.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Entities/VocabularyBookEntity.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/VocabularyDbContext.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/DatabaseInitializer.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj`
- Create: `src/services/ruoyu.vocabulary/src/Database/VocabularyDataIntegrityDiagnostics.cs`
- Create: `src/services/ruoyu.vocabulary/src/Database/VocabularyDataIntegrityReport.cs`
- Create: `src/services/ruoyu.vocabulary/src/Database/Migrations/20260729090000_MeaningBookIntegrity.cs`
- Create: `src/services/ruoyu.vocabulary/src/Database/Migrations/20260729090000_MeaningBookIntegrity.Designer.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Migrations/VocabularyDbContextModelSnapshot.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyDbContextModelTests.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyDataIntegrityDiagnosticsTests.cs`

**Interfaces:**
- Produces: required `VocabularyMeaningEntity.BookId`
- Produces: book FK with `DeleteBehavior.Restrict`
- Produces: `Task<VocabularyDataIntegrityReport> VocabularyDataIntegrityDiagnostics.InspectAndLogAsync(VocabularyDbContext, ILogger, CancellationToken)`

- [ ] **Step 1: Write failing EF model tests**

```csharp
[Fact]
public void Meaning_HasRequiredBookForeignKey_WithRestrictDelete()
{
    var entityType = _dbContext.Model.FindEntityType(typeof(VocabularyMeaningEntity))!;
    entityType.FindProperty(nameof(VocabularyMeaningEntity.BookId))!.IsNullable.Should().BeFalse();

    var bookForeignKey = entityType.GetForeignKeys().Single(
        fk => fk.PrincipalEntityType.ClrType == typeof(VocabularyBookEntity));
    bookForeignKey.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
}
```

Add a diagnostics test against a clean in-memory database and assert all returned counts are zero. Historical invalid rows cannot be inserted through the required EF model; the dirty-schema branch is verified from the generated PostgreSQL migration script in Step 6.

Add a test for the service-specific integrity SQL and assert it contains `NOT VALID`, both constraint names, conditional validation, and no `DELETE FROM vocabulary_meaning`. Expose the SQL builder as `internal` and grant `InternalsVisibleTo` to the Domain test project.

- [ ] **Step 2: Run the focused tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter "VocabularyDbContextModelTests|VocabularyDataIntegrityDiagnosticsTests"
```

Expected: model test fails because BookId is nullable and no book FK exists; diagnostics type is missing.

- [ ] **Step 3: Make the EF relation explicit**

Change the entity members:

```csharp
public string BookId { get; set; } = string.Empty;
public virtual VocabularyBookEntity? Book { get; set; }
```

Add `ICollection<VocabularyMeaningEntity> Meanings` to `VocabularyBookEntity`.

Configure:

```csharp
entity.Property(e => e.BookId).IsRequired();
entity.HasOne(e => e.Book)
    .WithMany(e => e.Meanings)
    .HasForeignKey(e => e.BookId)
    .OnDelete(DeleteBehavior.Restrict);
entity.HasIndex(e => new { e.BookId, e.VocabularyId });
```

- [ ] **Step 4: Add the compatibility migration**

Generate migration metadata:

```powershell
dotnet ef migrations add MeaningBookIntegrity --project src/services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj --startup-project src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj
```

Rename the two generated migration files to the exact `20260729090000_MeaningBookIntegrity` filenames, update their `[Migration]` identifier to the same value, and replace the generated destructive `AlterColumn`/FK operations in `Up` with PostgreSQL SQL that:

```sql
ALTER TABLE vocabulary_meaning
  ADD CONSTRAINT CK_vocabulary_meaning_book_id_required
  CHECK (book_id IS NOT NULL) NOT VALID;

ALTER TABLE vocabulary_meaning
  ADD CONSTRAINT FK_vocabulary_meaning_vocabulary_book_book_id
  FOREIGN KEY (book_id) REFERENCES vocabulary_book(id)
  ON DELETE RESTRICT NOT VALID;
```

Use a `DO $$` block to validate both constraints and set `book_id NOT NULL` only when:

```sql
NOT EXISTS (
  SELECT 1
  FROM vocabulary_meaning m
  LEFT JOIN vocabulary_book b ON b.id = m.book_id
  WHERE m.book_id IS NULL OR b.id IS NULL
)
```

`Down` removes the book FK/check and makes `book_id` nullable. Do not delete or reassign historical rows.

- [ ] **Step 5: Synchronize fresh-database SQL and diagnostics**

For `vocabulary_meaning` creation SQL, use:

```sql
book_id character varying(36) NOT NULL,
CONSTRAINT FK_vocabulary_meaning_vocabulary_book_book_id
  FOREIGN KEY (book_id) REFERENCES vocabulary_book(id) ON DELETE RESTRICT
```

Implement diagnostics with database-side `CountAsync` for:

```text
NullBookIdCount
OrphanBookIdCount
NormalizedDuplicateWordGroupCount
DuplicateMeaningGroupCount
```

Log only counts. Call diagnostics after database initialization.

After the shared initializer returns, always run an idempotent service-specific `EnsureMeaningBookIntegrityAsync`. It must query `pg_constraint`, add the same `NOT VALID` check/FK when missing, and conditionally validate/set `NOT NULL` when historical data is clean. This is required because the shared legacy-database compatibility path can stamp pending migration IDs after a duplicate-table error; schema integrity must not depend only on migration history.

- [ ] **Step 6: Run tests and generate a migration script**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter "VocabularyDbContextModelTests|VocabularyDataIntegrityDiagnosticsTests"
dotnet ef migrations script --project src/services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj --startup-project src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj --idempotent
```

Expected: focused tests pass; script contains the required check, book FK, `NOT VALID`, conditional validation, and no `DELETE FROM vocabulary_meaning`.

- [ ] **Step 7: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Database src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyDbContextModelTests.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyDataIntegrityDiagnosticsTests.cs src/services/ruoyu.vocabulary/src/Host/Program.cs
git commit -m "feat: enforce vocabulary meaning book integrity"
```

---

### Task 4: Word Normalization, Ownership, and Idempotent Import

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Models/VocabularyMeaningModel.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Repositories/IRepositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Services/VocabularyDomainService.cs`
- Delete: `src/services/ruoyu.vocabulary/src/Domain/BookCategories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Repositories/Repositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Repositories/UnitOfWork.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Service/Dtos/VocabularyDtos.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/TestBase.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyDomainServiceTests.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyImportIntegrityTests.cs`

**Interfaces:**
- Consumes: typed domain exceptions from Task 2
- Produces: `IVocabularyRepository.GetByNormalizedWordAsync(string normalizedWord)`
- Produces: `IVocabularyMeaningRepository.GetEquivalentAsync(string vocabularyId, string bookId, string normalizedPartOfSpeech, string meaning)`
- Produces: strict `VocabularyDomainService.AddOrUpdateAsync`

- [ ] **Step 1: Update test fixtures to create valid books**

Add this helper before adding meanings:

```csharp
protected async Task<VocabularyBookModel> CreateBookAsync(bool status = true)
{
    var book = new VocabularyBookModel
    {
        Id = Guid.NewGuid().ToString(),
        BookName = $"Book-{Guid.NewGuid():N}",
        Status = status,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };
    await _bookRepository.AddAsync(book);
    await _unitOfWork.SaveChangesAsync();
    return book;
}
```

Replace literal `book-1` fixture references with real book IDs.

- [ ] **Step 2: Write failing import-integrity tests**

Cover:

```csharp
[Fact] public async Task AddOrUpdateAsync_TrimsAndLowercasesWord();
[Fact] public async Task AddOrUpdateAsync_EquivalentWord_ReusesExistingWord();
[Fact] public async Task AddOrUpdateAsync_EquivalentMeaning_IsIdempotent();
[Fact] public async Task AddOrUpdateAsync_MissingBook_ThrowsResourceNotFound();
[Fact] public async Task AddOrUpdateAsync_DisabledBook_ThrowsBusinessRule();
[Fact] public async Task AddOrUpdateAsync_MissingWordId_ThrowsResourceNotFound();
[Fact] public async Task AddOrUpdateAsync_MissingMeaningId_ThrowsResourceNotFound();
[Fact] public async Task AddOrUpdateAsync_MeaningOwnedByAnotherWord_ThrowsConflict();
[Fact] public async Task AddOrUpdateAsync_MeaningOwnedByAnotherBook_ThrowsConflict();
[Fact] public async Task GetDetailAsync_DisabledBook_ThrowsBusinessRule();
```

Assert persisted row counts, not only returned values.

- [ ] **Step 3: Run tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter VocabularyImportIntegrityTests
```

Expected: failures reproduce missing book validation, accidental create-on-update, cross-owner update, lack of normalization, and duplicate meaning creation.

- [ ] **Step 4: Extend repository contracts and database queries**

Add exact signatures:

```csharp
Task<VocabularyModel?> GetByNormalizedWordAsync(string normalizedWord);
Task<VocabularyMeaningModel?> GetEquivalentAsync(
    string vocabularyId,
    string bookId,
    string normalizedPartOfSpeech,
    string meaning);
```

Implement normalized lookup with `v.Word.Trim().ToLower() == normalizedWord`. Implement equivalent meaning lookup with the same trim/lower rule for part of speech and trimmed meaning.

- [ ] **Step 5: Implement strict add/update semantics**

Use:

```csharp
private static string NormalizeWord(string word)
{
    var normalized = word.Trim().ToLowerInvariant();
    if (normalized.Length == 0)
        throw new DomainValidationException("Word is required.");
    return normalized;
}
```

The service algorithm must:

1. Require non-empty `meaning.BookId`.
2. Load the book; missing -> `ResourceNotFoundException`; disabled on new meaning -> `BusinessRuleException`.
3. If `vocabulary.Id` is present, require that exact word; otherwise find by normalized word and create only if absent.
4. If `meaning.Id` is present, require that exact meaning and verify both owner IDs.
5. If `meaning.Id` is absent, find the equivalent composite and reuse it.
6. Save normalized word and trimmed meaning/part of speech.

`GetDetailAsync` must load the requested book first and reject missing or disabled books before returning meanings, so disabled and orphaned meanings cannot be exposed through the public detail endpoint.

Change `VocabularyMeaningModel.BookId` and `VocabularyMeaningDto.BookId` to non-null strings.

- [ ] **Step 6: Map database conflicts safely**

In `UnitOfWork`, map PostgreSQL `23505` and `23503` to:

```csharp
throw new ConflictException("The requested vocabulary data conflicts with existing data.", ex);
```

Do not include PostgreSQL details in the public message.

- [ ] **Step 7: Run focused and existing domain tests**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter "VocabularyImportIntegrityTests|VocabularyDomainServiceTests"
```

Expected: all selected tests pass.

- [ ] **Step 8: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Domain src/services/ruoyu.vocabulary/src/Database/Repositories src/services/ruoyu.vocabulary/src/Service/Dtos/VocabularyDtos.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests
git commit -m "fix: enforce vocabulary import ownership"
```

---

### Task 5: Book Lifecycle and Database-Side Queries

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Repositories/IRepositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Services/VocabularyBookDomainService.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Repositories/Repositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyBookDomainServiceTests.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyBookDomainServiceAdditionalTests.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyBookLifecycleTests.cs`

**Interfaces:**
- Produces: repository-side `SearchAsync`, active list, filters, distinct values, word projection, and `HasMeaningsAsync`
- Produces: update-only existing book behavior and safe delete behavior

- [ ] **Step 1: Write failing lifecycle and query tests**

Add:

```csharp
[Fact] public async Task AddOrUpdateAsync_UnknownNonEmptyId_ThrowsResourceNotFound();
[Fact] public async Task DeleteAsync_UnknownBook_ThrowsResourceNotFound();
[Fact] public async Task DeleteAsync_UsedBook_ThrowsConflict();
[Fact] public async Task DeleteAsync_EmptyBook_RemovesBook();
[Fact] public async Task GetAllAsync_ExcludesDisabledBooks();
[Fact] public async Task SearchAsync_IncludesDisabledBooksForAdmin();
[Fact] public async Task GetWordsAsync_UnknownBook_ThrowsResourceNotFound();
```

Also verify paging returns 100 maximum items only when the caller has already passed validated bounds.

- [ ] **Step 2: Run tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter VocabularyBookLifecycleTests
```

Expected: update and delete unknown IDs do not throw, used books delete, and public list includes disabled books.

- [ ] **Step 3: Move query operations into repository contracts**

Add:

```csharp
Task<List<VocabularyBookModel>> GetActiveAsync();
Task<(List<VocabularyBookModel> Items, int TotalCount)> SearchAsync(string keyword, int page, int size);
Task<List<VocabularyBookModel>> GetByCategoryAsync(string category, string? grade);
Task<List<string>> GetDistinctCategoriesAsync();
Task<List<string>> GetDistinctEducationLevelsAsync();
Task<List<string>> GetDistinctGradesAsync();
Task<List<string>> GetDistinctGradesByEducationLevelAsync(string educationLevel);
Task<bool> HasMeaningsAsync(string bookId);
Task<List<VocabularyModel>> GetWordsAsync(string bookId);
```

Implement each with `IQueryable`, `CountAsync`, `Skip`, `Take`, `Distinct`, and database-side joins. Apply `AsNoTracking()` to read-only queries.

- [ ] **Step 4: Enforce lifecycle semantics**

`AddOrUpdateAsync` uses:

```csharp
if (!string.IsNullOrWhiteSpace(book.Id))
{
    existing = await _bookRepository.GetByIdAsync(book.Id)
        ?? throw new ResourceNotFoundException("Vocabulary book was not found.");
}
```

`DeleteAsync` checks existence, then `HasMeaningsAsync`; used -> `ConflictException("A vocabulary book with meanings cannot be deleted. Disable it instead.")`.

Public `GetAllAsync` calls `GetActiveAsync`; admin search keeps both statuses.

- [ ] **Step 5: Run book tests**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter "VocabularyBook"
```

Expected: all book tests pass with database-side repository methods.

- [ ] **Step 6: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Domain/Repositories/IRepositories.cs src/services/ruoyu.vocabulary/src/Domain/Services/VocabularyBookDomainService.cs src/services/ruoyu.vocabulary/src/Database/Repositories/Repositories.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests
git commit -m "fix: protect vocabulary book lifecycle"
```

---

### Task 6: Same-Book Question Generation

**Files:**
- Create: `src/services/ruoyu.vocabulary/src/Domain/Models/VocabularyQuestionModel.cs`
- Create: `src/services/ruoyu.vocabulary/src/Domain/Models/VocabularyQuestionOptionModel.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Repositories/IRepositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Domain/Services/VocabularyDomainService.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Database/Repositories/Repositories.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyQuestionTests.cs`

**Interfaces:**
- Produces: `VocabularyDomainService.CreateQuestionAsync(string wordId, string bookId, bool chineseToEnglish)`
- Produces: repository candidate methods scoped by book and distinct vocabulary

- [ ] **Step 1: Write failing cross-book and duplicate tests**

Seed two enabled books with overlapping word/meaning counts. Cover:

```csharp
[Fact] public async Task CreateQuestionAsync_ChineseToEnglish_UsesOnlyCurrentBook();
[Fact] public async Task CreateQuestionAsync_EnglishToChinese_UsesOnlyCurrentBook();
[Fact] public async Task CreateQuestionAsync_ExcludesCorrectAnswer();
[Fact] public async Task CreateQuestionAsync_DeduplicatesWordsWithMultipleMeanings();
[Theory] public async Task CreateQuestionAsync_FewerThanThreeDistractors_ThrowsBusinessRule(bool chineseToEnglish);
[Fact] public async Task CreateQuestionAsync_DisabledBook_ThrowsBusinessRule();
```

Assert exactly four unique options and exactly one correct option.

- [ ] **Step 2: Run tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj --configuration Release --filter VocabularyQuestionTests
```

Expected: cross-book words appear in Chinese-to-English mode and insufficient candidates do not raise the expected 422-domain exception.

- [ ] **Step 3: Add book-scoped candidate contracts**

```csharp
Task<List<VocabularyModel>> GetRandomByBookExceptAsync(
    string bookId,
    string excludeVocabularyId,
    int count);

Task<List<VocabularyMeaningModel>> GetRandomDistinctVocabularyExceptAsync(
    string bookId,
    string excludeVocabularyId,
    int count);
```

For words, first build distinct candidate IDs from `VocabularyMeanings` filtered by `bookId` and excluded ID, then query `Vocabularies.Where(v => candidateIds.Contains(v.Id))`, order by `EF.Functions.Random()`, and take `count`.

For meanings, randomly choose distinct vocabulary IDs first, then fetch one deterministic meaning per chosen ID for the same book. At most three selected IDs may be grouped in memory; the candidate set itself must remain database-side.

- [ ] **Step 4: Move question rules into the domain service**

Create:

```csharp
public sealed class VocabularyQuestionModel
{
    public string Word { get; init; } = string.Empty;
    public IReadOnlyList<VocabularyQuestionOptionModel> Options { get; init; }
        = Array.Empty<VocabularyQuestionOptionModel>();
}
```

`CreateQuestionAsync` validates active book and current meaning, requests exactly three candidates, removes duplicate option text, and throws:

```csharp
throw new BusinessRuleException("The vocabulary book does not contain enough distinct words to create a question.");
```

Shuffle only the final four in-memory options.

- [ ] **Step 5: Map the domain result without changing the DTO**

`GetQuestion` selects the requested/random direction and maps `VocabularyQuestionModel` to the existing `QuestionResponse` and `OptionDto`. Do not build distractors in the HTTP endpoint.

- [ ] **Step 6: Run question tests**

Run the filtered command again.

Expected: all question tests pass; each mode has four unique options from the target book.

- [ ] **Step 7: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Domain src/services/ruoyu.vocabulary/src/Database/Repositories/Repositories.cs src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Domain.Tests/VocabularyQuestionTests.cs
git commit -m "fix: isolate vocabulary question distractors"
```

---

### Task 7: Identity Login, JWT Validation, Admin Policy, and CSRF

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj`
- Modify: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/Ruoyu.Study.Vocabulary.Service.Tests.csproj`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityServiceOptions.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/AdminAuthenticationOptions.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityTokenRequest.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityTokenResponse.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityUserInfo.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityLoginResult.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IIdentityTokenClient.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/IdentityTokenClient.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/AdminAuthEndpoints.cs`
- Create: `src/services/ruoyu.vocabulary/src/Host/Authentication/CookieCsrfMiddleware.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Host/Program.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/TestInfrastructure/FakeIdentityHandler.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/TestInfrastructure/VocabularyWebApplicationFactory.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/AdminAuthenticationTests.cs`

**Interfaces:**
- Consumes: `VocabularyHttpResponse`
- Produces: `Task<IdentityLoginResult> IIdentityTokenClient.LoginAsync(string username, string password, CancellationToken)`
- Produces: `VocabularyAdmin` authorization policy
- Produces: `/admin/auth/login`, `/admin/auth/session`, `/admin/auth/logout`

- [ ] **Step 1: Write failing HTTP authentication tests**

Using `WebApplicationFactory<Program>` and a fake named Identity handler, cover:

```csharp
[Fact] public async Task AdminEndpoint_WithoutToken_Returns401Envelope();
[Fact] public async Task AdminEndpoint_WithRegularUserToken_Returns403Envelope();
[Fact] public async Task Login_AdminIdentityResponse_SetsHttpOnlyCookie();
[Fact] public async Task Login_InvalidCredentials_Returns401WithoutCookie();
[Fact] public async Task Login_RegularUser_Returns403WithoutCookie();
[Fact] public async Task Login_MissingProductionAppCredentials_Returns503();
[Fact] public async Task Login_IdentityUnavailable_Returns502();
[Fact] public async Task Login_ForwardsCamelCaseBodyAndServerCredentials();
[Fact] public async Task AdminCookie_AllowsBookAndVocabularyManagementReads();
[Fact] public async Task Logout_DeletesCookieAndSubsequentAdminRequestReturns401();
[Fact] public async Task CookieWrite_WithoutRequestedWithHeader_Returns403();
[Fact] public async Task BearerWrite_DoesNotRequireCookieCsrfHeader();
```

Generate test JWTs with issuer `QuantumZhou.Identity`, audience `QuantumZhou.microservices`, and optional `role=admin`. Configure test JwtBearer with a static signing key rather than calling a real discovery endpoint.

The test factory sets `Database:InitializeOnStartup=false`, replaces `VocabularyDbContext` with EF Core InMemory, and configures the fake named Identity handler. Add the existing stable test package:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" Version="8.0.11" />
```

- [ ] **Step 2: Run authentication tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/Ruoyu.Study.Vocabulary.Service.Tests.csproj --configuration Release --filter AdminAuthenticationTests
```

Expected: tests fail because authentication services and endpoints are absent and admin endpoints return 200 anonymously.

- [ ] **Step 3: Add the stable JWT package and options**

Add:

```xml
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="8.0.11" />
```

Use options:

```csharp
public sealed class IdentityServiceOptions
{
    public const string SectionName = "IdentityService";
    public string Authority { get; set; } = "http://localhost:5002";
    public string Issuer { get; set; } = "QuantumZhou.Identity";
    public string Audience { get; set; } = "QuantumZhou.microservices";
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
}
```

`AdminAuthenticationOptions` contains `CookieName` and `CookieSecure`.

- [ ] **Step 4: Implement the Identity token client**

Send `IdentityTokenRequest` with properties `GrantType`, `Username`, `Password`, serialized as camelCase. Add `X-Admin-AppId` and `X-Admin-AppSecret` only from options. Return `IdentityLoginResult` with nested statuses `Success`, `InvalidCredentials`, and `Unavailable`; include `IdentityTokenResponse` only for `Success`.

Do not log request/response bodies. Configure the named client timeout to 30 seconds.

- [ ] **Step 5: Configure JWT Bearer and the admin policy**

Configure:

```csharp
options.Authority = identityOptions.Authority;
options.Audience = identityOptions.Audience;
options.RequireHttpsMetadata = false;
options.MapInboundClaims = false;
options.TokenValidationParameters = new TokenValidationParameters
{
    ValidateIssuer = true,
    ValidIssuer = identityOptions.Issuer,
    ValidateAudience = true,
    ValidAudience = identityOptions.Audience,
    ValidateLifetime = true,
    ClockSkew = TimeSpan.FromSeconds(30),
    RoleClaimType = "role"
};
```

`OnMessageReceived` reads the configured Cookie only when no Bearer token exists. `OnChallenge` and `OnForbidden` write the uniform 401/403 envelope once and call `HandleResponse()`.

Add:

```csharp
options.AddPolicy("VocabularyAdmin", policy =>
{
    policy.RequireAuthenticatedUser();
    policy.RequireRole("admin");
});
```

Apply `.RequireAuthorization("VocabularyAdmin")` to the management route group only.

Guard startup initialization with:

```csharp
if (builder.Configuration.GetValue("Database:InitializeOnStartup", true))
{
    await DatabaseInitializer.InitializeAsync(dbContext, loggerFactory);
}
```

Keep the default `true`; only the test factory sets it to `false`. Add `public partial class Program { }` after `app.Run()` so `WebApplicationFactory<Program>` can host the application.

- [ ] **Step 6: Implement auth endpoints and Cookie behavior**

Login:

```csharp
app.MapPost("/admin/auth/login", LoginAsync).AllowAnonymous();
app.MapGet("/admin/auth/session", GetSession).RequireAuthorization("VocabularyAdmin");
app.MapPost("/admin/auth/logout", Logout).AllowAnonymous();
```

Require configured AppId/AppSecret outside Testing/Development, reject non-admin `UserInfo.Roles`, set HttpOnly/Strict Cookie, and return only non-sensitive session data.

Logout deletes the same Cookie with matching Path, SameSite, HttpOnly, and Secure options.

- [ ] **Step 7: Implement Cookie-only CSRF protection**

For unsafe `/admin` requests, skip login/logout, skip requests with a Bearer Authorization header, and require:

```csharp
context.Request.Headers["X-Requested-With"] == "XMLHttpRequest"
```

only when the admin Cookie is present. Failure returns a 403 envelope.

Pipeline order:

```csharp
app.UseAuthentication();
app.UseMiddleware<CookieCsrfMiddleware>();
app.UseAuthorization();
```

- [ ] **Step 8: Run authentication tests**

Run the filtered command again.

Expected: all authentication, role, Cookie, logout, credentials-forwarding, 502/503, and CSRF tests pass.

- [ ] **Step 9: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Host src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests
git commit -m "feat: secure vocabulary admin endpoints"
```

---

### Task 8: Endpoint Validation, Status Codes, Catch-Alls, and Public Compatibility

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpResponse.cs`
- Modify: `src/services/ruoyu.vocabulary/src/Host/Program.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/VocabularyHttpEndpointTests.cs`
- Create: `src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/PublicApiCompatibilityTests.cs`

**Interfaces:**
- Consumes: typed domain exceptions, auth policy, question domain result
- Produces: uniform envelope and documented 400/401/403/404/409/422/500 behavior
- Produces: anonymous `/health` and protected API catch-alls

- [ ] **Step 1: Write failing endpoint tests**

Cover:

```csharp
[Theory]
[InlineData("/api/vocabulary?keyword=x&page=-1&size=20")]
[InlineData("/api/vocabulary?keyword=x&page=1&size=101")]
public async Task VocabularySearch_InvalidPaging_Returns400Envelope(string path);

[Fact] public async Task UpdateUnknownBook_Returns404Envelope();
[Fact] public async Task DeleteUsedBook_Returns409Envelope();
[Fact] public async Task QuestionWithTooFewCandidates_Returns422Envelope();
[Fact] public async Task RepositoryFailure_ReturnsGeneric500Envelope();
[Fact] public async Task UnknownApiPath_Returns404Envelope();
[Fact] public async Task UnknownAdminPath_WithoutAuth_Returns401Envelope();
[Fact] public async Task Health_IsAnonymousAndUsesEnvelope();
```

Public compatibility tests call all four `/api/*` routes without auth and assert they do not return 401/403 and retain `success` plus existing `data` shapes.

- [ ] **Step 2: Run endpoint tests and verify RED**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests/Ruoyu.Study.Vocabulary.Service.Tests.csproj --configuration Release --filter "VocabularyHttpEndpointTests|PublicApiCompatibilityTests"
```

Expected: tests fail due direct exception messages, normalized oversized paging, missing catch-alls, and missing health endpoint.

- [ ] **Step 3: Remove endpoint-wide catch blocks**

Delete every:

```csharp
catch (Exception ex)
{
    return VocabularyHttpResponse.Internal(ex.Message);
}
```

Let typed and unexpected exceptions reach `VocabularyExceptionMiddleware`.

- [ ] **Step 4: Centralize paging validation**

Add a helper returning defaults for zero and throwing `DomainValidationException` for negative, greater-than-100 size, or overflow:

```csharp
private static (int Page, int Size) NormalizePaging(int page, int size)
{
    page = page == 0 ? 1 : page;
    size = size == 0 ? 20 : size;
    if (page < 1 || size < 1 || size > 100 || (long)(page - 1) * size > int.MaxValue)
        throw new DomainValidationException("Paging parameters are invalid.");
    return (page, size);
}
```

- [ ] **Step 5: Add health and API catch-alls before SPA fallback**

Map:

```csharp
app.MapGet("/health", () => VocabularyHttpResponse.Ok(new { status = "healthy" }))
    .AllowAnonymous();
app.MapMethods("/api/{**path}", AllHttpMethods, () =>
    VocabularyHttpResponse.NotFound("API endpoint was not found."));
app.MapMethods("/admin/{**path}", AllHttpMethods, () =>
    VocabularyHttpResponse.NotFound("Admin endpoint was not found."))
    .RequireAuthorization("VocabularyAdmin");
app.MapFallbackToFile("index.html").AllowAnonymous();
```

Exact API routes must be mapped before catch-alls. Use a concrete `string[] AllHttpMethods` containing GET, POST, PUT, PATCH, DELETE, OPTIONS.

- [ ] **Step 6: Run endpoint and compatibility tests**

Run the filtered command again.

Expected: all selected tests pass, internal exception text is absent, and anonymous public routes are preserved.

- [ ] **Step 7: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Service src/services/ruoyu.vocabulary/src/Host/Program.cs src/services/ruoyu.vocabulary/src/Tests/Ruoyu.Study.Vocabulary.Service.Tests
git commit -m "fix: unify vocabulary HTTP behavior"
```

---

### Task 9: Vue Login State and Typed Error Handling

**Files:**
- Modify: `src/services/ruoyu.vocabulary/frontend/package.json`
- Create: `src/services/ruoyu.vocabulary/frontend/tsconfig.type-tests.json`
- Create: `src/services/ruoyu.vocabulary/frontend/type-tests/auth-contract.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/apiError.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/authApi.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/authState.ts`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/services/api.ts`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/main.ts`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/router/index.ts`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/App.vue`
- Create: `src/services/ruoyu.vocabulary/frontend/src/views/LoginView.vue`
- Create: `src/services/ruoyu.vocabulary/frontend/src/views/ForbiddenView.vue`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/views/BooksView.vue`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/views/ImportView.vue`
- Modify: `src/services/ruoyu.vocabulary/frontend/src/styles/app.scss`

**Interfaces:**
- Produces: `ApiError`
- Produces: `login(username, password)`, `restoreSession()`, `logout()`, `isAuthenticated`, `currentUser`
- Consumes: `/admin/auth/login`, `/admin/auth/session`, `/admin/auth/logout`

- [ ] **Step 1: Write a dependency-free TypeScript contract test**

Add `type-tests/auth-contract.ts`:

```ts
import { isAuthenticated, currentUser, login, logout, restoreSession } from '@/services/authState'
import { ApiError, getApiError } from '@/services/apiError'

void isAuthenticated.value
void currentUser.value
const loginResult: Promise<void> = login('admin', 'secret')
const logoutResult: Promise<void> = logout()
const restoreResult: Promise<void> = restoreSession()
const error: ApiError = getApiError(new Error('failure'))
void loginResult
void logoutResult
void restoreResult
void error.status
```

Add:

```json
"test:types": "vue-tsc -p tsconfig.type-tests.json --noEmit"
```

The type-test config extends `tsconfig.app.json` and includes `src/**/*.ts`, `src/**/*.vue`, and `type-tests/**/*.ts`.

- [ ] **Step 2: Run the type contract and verify RED**

```powershell
npm --prefix src/services/ruoyu.vocabulary/frontend run test:types
```

Expected: compile failure because `authState` and `apiError` do not exist.

- [ ] **Step 3: Implement typed API errors**

```ts
export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status?: number
  ) {
    super(message)
    this.name = 'ApiError'
  }
}
```

`getApiError(error: unknown)` returns an existing `ApiError`, converts Axios errors using response status and public envelope message, and otherwise returns `ApiError('Network error')`.

Update Axios to:

```ts
const api = axios.create({
  timeout: 30000,
  withCredentials: true,
  headers: { 'X-Requested-With': 'XMLHttpRequest' }
})
```

Do not add Authorization headers or token storage.

Export `setAuthFailureHandlers(onUnauthorized, onForbidden)` from `api.ts`; the interceptor calls these handlers for 401 and 403 before rejecting `ApiError`. `api.ts` must not import `authState` or the router, avoiding a circular dependency.

- [ ] **Step 4: Implement authentication state**

Use Vue `ref` without a new dependency:

```ts
export const isAuthenticated = ref(false)
export const currentUser = ref<AdminSession | null>(null)
```

`login` calls the login endpoint, sets session state, and never retains the password. `restoreSession` treats 401 as anonymous and rethrows 403. `logout` calls the backend in `try/finally` and always clears local state.

Export `clearSession()` for the application bootstrap to clear both refs.

- [ ] **Step 5: Add routes and guards**

Routes:

```ts
{ path: '/login', name: 'login', component: LoginView, meta: { public: true } }
{ path: '/forbidden', name: 'forbidden', component: ForbiddenView, meta: { public: true } }
{ path: '/books', name: 'books', component: BooksView }
{ path: '/import', name: 'import', component: ImportView }
```

Before protected navigation, call `restoreSession` once. Redirect anonymous users to `/login`; route 403 to `/forbidden`.

In `main.ts`, call `setAuthFailureHandlers` with callbacks that clear the session and use the existing router to navigate to `/login` or `/forbidden`. This keeps transport, state, and routing modules acyclic.

- [ ] **Step 6: Implement login, forbidden, shell, and logout UI**

`LoginView` contains username/password fields with no default credentials, validation, loading state, and generic credential errors. `App.vue` renders management navigation and logout only when authenticated. `ForbiddenView` explains that an Identity administrator role is required and offers logout/back-to-login.

- [ ] **Step 7: Remove `any` from existing views**

Replace every `catch (e: any)` with:

```ts
catch (error: unknown) {
  ElMessage.error(getApiError(error).message)
}
```

Use status-specific copy for 404/409/422 where the action benefits from it.

- [ ] **Step 8: Run type contract and production build**

```powershell
npm --prefix src/services/ruoyu.vocabulary/frontend run test:types
npm --prefix src/services/ruoyu.vocabulary/frontend run build
```

Expected: both commands exit 0; build outputs into the existing Vocabulary `wwwroot` target.

- [ ] **Step 9: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/frontend
git commit -m "feat: add vocabulary admin login UI"
```

---

### Task 10: Deployment Configuration and Self-Contained Runtime

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Host/appsettings.json`
- Modify: `src/services/ruoyu.vocabulary/start.sh`
- Modify: `src/services/ruoyu.vocabulary/src/Host/Dockerfile` only if publish verification exposes missing files
- Modify: `src/services/ruoyu.vocabulary/docs/development/Deployment.md`
- Modify: `src/services/ruoyu.vocabulary/frontend/docs/frontend-spec.md`

**Interfaces:**
- Produces: Docker-network Identity authority and secret environment inputs
- Preserves: one image, one container, static frontend, port 5008

- [ ] **Step 1: Write a configuration regression check**

Before editing, run:

```powershell
rg -n "AuthSettings|234565424234234|20100" src/services/ruoyu.vocabulary
```

Expected: the hard-coded unused `AuthSettings:AdminClientSecret` is found and must be removed; no new secret replacement may be committed.

- [ ] **Step 2: Replace unsafe/default configuration**

Remove `AuthSettings`. Add non-secret defaults:

```json
"IdentityService": {
  "Authority": "http://localhost:5002",
  "Issuer": "QuantumZhou.Identity",
  "Audience": "QuantumZhou.microservices",
  "AppId": "",
  "AppSecret": ""
},
"AdminAuthentication": {
  "CookieName": "ruoyuVocabularyAdmin",
  "CookieSecure": false
}
```

- [ ] **Step 3: Pass deployment values without logging secrets**

In `start.sh`, define task-specific variables:

```bash
IDENTITY_AUTHORITY="${VOCABULARY_IDENTITY_AUTHORITY:-http://ruoyu-identity:5002}"
IDENTITY_APP_ID="${VOCABULARY_IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${VOCABULARY_IDENTITY_APP_SECRET:-}"
COOKIE_SECURE="${VOCABULARY_COOKIE_SECURE:-false}"
```

Pass them as:

```bash
-e IdentityService__Authority="${IDENTITY_AUTHORITY}" \
-e IdentityService__AppId="${IDENTITY_APP_ID}" \
-e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
-e AdminAuthentication__CookieSecure="${COOKIE_SECURE}" \
```

Do not echo their values.

- [ ] **Step 4: Verify build artifacts and secret scan**

```powershell
rg -n "234565424234234|ADMIN_BOOTSTRAP_PASSWORD|Qwer1234" src/services/ruoyu.vocabulary
dotnet publish src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj --configuration Release --output .artifacts/vocabulary-publish
Test-Path '.artifacts/vocabulary-publish/Ruoyu.Study.Vocabulary.Host.dll'
```

Expected: no hard-coded credential match; publish exits 0 and Host DLL exists. Do not delete unrelated artifact directories; remove only the explicitly created `.artifacts/vocabulary-publish` after its absolute path is verified.

- [ ] **Step 5: Reconcile deployment documentation**

Confirm `Deployment.md` and `frontend-spec.md` match the implemented environment variable names, Cookie behavior, 5008 port, health route, and same-image static hosting.

- [ ] **Step 6: Commit**

```powershell
git add -- src/services/ruoyu.vocabulary/src/Host/appsettings.json src/services/ruoyu.vocabulary/start.sh src/services/ruoyu.vocabulary/src/Host/Dockerfile src/services/ruoyu.vocabulary/docs/development/Deployment.md src/services/ruoyu.vocabulary/frontend/docs/frontend-spec.md
git commit -m "chore: configure vocabulary identity deployment"
```

---

### Task 11: Full Verification and Documentation Reconciliation

**Files:**
- Modify: `src/services/ruoyu.vocabulary/docs/development/Testing.md` only if implemented commands or scope differ
- Modify: `src/services/ruoyu.vocabulary/docs/development/ErrorHandling.md` only if final public messages/status mapping differ
- Modify: `src/services/ruoyu.vocabulary/docs/overview/SecureSelfContainedServiceDesign.md` only to reconcile verified implementation facts

**Interfaces:**
- Consumes: all prior tasks
- Produces: fresh evidence for tests, backend build, frontend build, HTTP behavior, migration script, and scoped diff

- [ ] **Step 1: Run all backend tests**

```powershell
dotnet test src/services/ruoyu.vocabulary/src/Ruoyu.Study.Vocabulary.sln --configuration Release
```

Expected: exit 0, zero failed tests, no skipped security/integrity tests.

- [ ] **Step 2: Run backend Release build**

```powershell
dotnet build src/services/ruoyu.vocabulary/src/Ruoyu.Study.Vocabulary.sln --configuration Release --no-restore
```

Expected: exit 0 with zero errors. Investigate and remove new warnings introduced by this change.

- [ ] **Step 3: Run frontend type and production builds**

```powershell
npm --prefix src/services/ruoyu.vocabulary/frontend run test:types
npm --prefix src/services/ruoyu.vocabulary/frontend run build
```

Expected: both exit 0.

- [ ] **Step 4: Verify the database migration artifact**

```powershell
dotnet ef migrations script --project src/services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj --startup-project src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj --idempotent
```

Expected: script includes both FKs, `ON DELETE RESTRICT`, compatibility `NOT VALID`, conditional validation, and no automatic orphan deletion.

- [ ] **Step 5: Run HTTP smoke verification**

Start the test host or local service with fake/test Identity and execute:

```text
GET  /health                                  -> 200
GET  /admin/vocabulary-books                  -> 401 without Cookie
POST /admin/auth/login                        -> 401 bad credentials
POST /admin/auth/login                        -> 403 regular Identity user
POST /admin/auth/login                        -> 200 admin + HttpOnly Cookie
GET  /admin/vocabulary-books                  -> 200 with admin Cookie
POST /admin/auth/logout                       -> 200 + expired Cookie
GET  /admin/vocabulary-books                  -> 401 after logout
GET  /api/vocabulary-books/all                -> not 401/403
GET  /api/not-a-real-route                    -> 404 envelope
GET  /admin/not-a-real-route                  -> 401 anonymous, 404 admin
```

If a real Identity/AppId/AppSecret is available, repeat login against it. If it is not available, report fake-Identity evidence separately and list real deployment credentials as an operator prerequisite.

- [ ] **Step 6: Inspect the complete scoped diff**

```powershell
git status --short
git diff --check
git diff --stat
git diff -- src/services/ruoyu.vocabulary PROJECT.md
```

Expected: no unrelated files introduced by this task, no whitespace errors in task files, and docs match code.

- [ ] **Step 7: Reconcile formal docs**

Compare every final route, option name, constraint, status code, and verification command with the formal docs. Update only mismatches discovered from code or command output. Do not record passing results as permanent audit history.

- [ ] **Step 8: Final commit**

```powershell
git add -- src/services/ruoyu.vocabulary PROJECT.md
git commit -m "docs: reconcile secure vocabulary implementation"
```

If reconciliation produces no diff, do not create an empty commit.
