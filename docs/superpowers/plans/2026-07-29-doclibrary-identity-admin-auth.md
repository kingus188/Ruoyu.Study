# DocLibrary Identity Admin Authentication Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Protect DocLibrary's browser administration surface with a cryptographically validated Identity bootstrap-admin session while preserving a separately authenticated, read-only QuestionBank integration.

**Architecture:** DocLibrary proxies password, refresh, and revoke calls to Identity and stores the returned token pair only in HttpOnly cookies. The same issuer, audience, lifetime, and JWKS trust settings are used for explicit login-time token validation and request-pipeline JWT Bearer validation; a dedicated admin policy protects `/admin/*`, while a fixed-time service-key handler protects `/internal/question-bank/*`. The existing self-hosted Vue SPA remains anonymous to load, owns no token material, and uses one shared Axios client to coordinate session refresh.

**Tech Stack:** .NET 8 minimal APIs, ASP.NET Core JWT Bearer/authorization, Identity OIDC discovery and JWKS, xUnit + Moq + FluentAssertions + ASP.NET Core TestHost, Vue 3.5 + TypeScript + Axios + Element Plus + Vite.

## Global Constraints

- Update formal DocLibrary documentation before implementation code; the approved specification is `src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/`.
- Do not modify Identity's bootstrap-admin seeding or role-injection logic.
- Use only Identity `POST /api/auth/token`, `POST /api/auth/revoke`, OIDC discovery, and JWKS.
- Password-grant JSON field names are exactly `grantType`, `username`, and `password`; refresh uses `grantType` and `refreshToken`.
- Validate JWT signature, issuer `QuantumZhou.Identity`, audience `QuantumZhou.microservices`, and lifetime with 30-second clock skew before accepting a session.
- Require an administrator role using a case-insensitive comparison with `admin`.
- Never log or return passwords, access tokens, refresh tokens, cookies, QuestionBank service keys, or Identity AppSecret values.
- Access and refresh tokens stay in HttpOnly, SameSite=Strict cookies and never enter browser storage or response JSON.
- `/health`, static assets, SPA fallback, login, refresh, and logout remain anonymously reachable.
- Existing admin domain endpoints remain under `/admin/*` and require the administrator policy.
- QuestionBank receives only three GET endpoints under `/internal/question-bank/*`; administrator JWTs do not authorize these endpoints.
- Remove the import-status write endpoint and all runtime reads/writes/creation of `document_parse_imports`; do not automatically drop an existing legacy table.
- Keep the existing single-container frontend build, `wwwroot` static hosting, HTTP port 5012, and Docker deployment shape.
- Do not add a frontend test dependency; verify the frontend with `npm run build`.

---

## File Structure

### Backend authentication

- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/DocLibraryAuthenticationConstants.cs`: policy, scheme, header, and cookie names.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityServiceOptions.cs`: Authority, Issuer, Audience, RequireHttpsMetadata, AppId, and AppSecret binding.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/DocLibraryCookieOptions.cs`: configurable Secure flag.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationModels.cs`: internal Identity request/response and validated-session records with explicit JSON names.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IIdentityAuthenticationService.cs`: password, refresh, and revoke boundary.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationService.cs`: safe HTTP protocol adapter for Identity.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IIdentityTokenValidator.cs`: explicit access-token validation boundary.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityTokenValidator.cs`: OIDC/JWKS-backed JWT validation and administrator-role enforcement.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/QuestionBankServiceKeyAuthenticationHandler.cs`: fixed-time internal credential authentication.
- Create `src/services/ruoyu.doclibrary/src/Host/Authentication/AdminAuthEndpoints.cs`: login, refresh, logout, session, and cookie handling.
- Create `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocLibraryAuthorizationPolicies.cs`: policy-name constants shared by Service route mappings and Host registration without creating a reverse project reference.
- Modify `src/services/ruoyu.doclibrary/src/Host/Program.cs`: service registration, authentication middleware, policies, endpoint ordering, and protected mappings.
- Modify `src/services/ruoyu.doclibrary/src/Host/appsettings.json`: non-secret Identity and cookie defaults plus empty internal-key placeholder.
- Modify `src/services/ruoyu.doclibrary/src/Host/Ruoyu.Study.DocLibrary.Host.csproj`: stable JWT Bearer package.

### Authorization and QuestionBank boundary

- Modify every file under `src/services/ruoyu.doclibrary/src/Service/Endpoints/` that creates an `/admin/*` route group: attach the `DocLibraryAdmin` policy.
- Modify `src/services/ruoyu.doclibrary/src/Service/Endpoints/QuestionBankImportEndpoints.cs`: expose only the three internal GET routes and attach the service-key policy.
- Modify `src/services/ruoyu.doclibrary/src/Domain/Services/IQuestionBankImportService.cs`: remove import-state parameters and write methods.
- Modify `src/services/ruoyu.doclibrary/src/Service/QuestionBankImportService.cs`: query all parsed documents without joining import state and remove writeback logic.
- Create `src/services/ruoyu.doclibrary/src/Domain/Models/QuestionBankReadModels.cs`: parsed-document, block, and image response models retained after deleting import-state models.
- Delete `src/services/ruoyu.doclibrary/src/Domain/Models/DocumentParseImportModel.cs`.
- Delete `src/services/ruoyu.doclibrary/src/Domain/Repositories/IDocumentParseImportRepository.cs`.
- Delete `src/services/ruoyu.doclibrary/src/Database/Entities/DocumentParseImportEntity.cs`.
- Delete `src/services/ruoyu.doclibrary/src/Database/Repositories/DocumentParseImportRepository.cs`.
- Modify `src/services/ruoyu.doclibrary/src/Database/DocLibraryDbContext.cs`: remove the legacy runtime DbSet/model mapping.
- Modify `src/services/ruoyu.doclibrary/src/Database/DatabaseInitializer.cs`: stop creating `document_parse_imports`.

### Backend tests

- Modify `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj`: reference Host and `Microsoft.AspNetCore.Mvc.Testing` 8.0.11.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/IdentityAuthenticationServiceTests.cs`.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/IdentityTokenValidatorTests.cs`.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AdminAuthEndpointsTests.cs`.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AuthorizationBoundaryTests.cs`.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/TestAuthenticationHandler.cs`.
- Create `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/DocumentFileUploadAuthorizationTests.cs`.
- Modify `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/QuestionBankImportServiceTests.cs`: retain read regressions and remove import-state tests.
- Modify `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/TestHelpers/InMemoryDbContextFactory.cs`: remove legacy import-state setup if present.

### Frontend

- Create `src/services/ruoyu.doclibrary/frontend/src/services/httpClient.ts`: single credentialed Axios client, one shared refresh promise, one retry marker, and unauthorized callbacks.
- Create `src/services/ruoyu.doclibrary/frontend/src/services/authApi.ts`: typed login/session/logout calls with no token fields.
- Create `src/services/ruoyu.doclibrary/frontend/src/composables/useAdminSession.ts`: shared reactive session state.
- Create `src/services/ruoyu.doclibrary/frontend/src/views/LoginPage.vue`: username/password form and generic failure display.
- Modify `src/services/ruoyu.doclibrary/frontend/src/services/documentApi.ts`, `parseApi.ts`, `searchApi.ts`, and `exportApi.ts`: use the shared client.
- Modify `src/services/ruoyu.doclibrary/frontend/src/services/docApi.ts`: re-export authentication contracts.
- Modify `src/services/ruoyu.doclibrary/frontend/src/App.vue`: startup session gate, login view, protected shell, and logout.
- Modify `src/services/ruoyu.doclibrary/frontend/src/components/Sidebar.vue`: render the validated username rather than hardcoded `admin`.
- Modify `src/services/ruoyu.doclibrary/frontend/src/components/Topbar.vue`: expose a logout action.
- Create `src/services/ruoyu.doclibrary/frontend/src/styles/pages/_login.scss` and modify `src/services/ruoyu.doclibrary/frontend/src/styles/app.scss`: login and unauthorized-state styles using existing tokens.

### Deployment and verification assets

- Modify `src/services/ruoyu.doclibrary/start.sh`: inject Identity Authority/AppId/AppSecret, CookieSecure, and QuestionBank key from deployment environment without hardcoded secrets.
- Modify `script/env-script/06-consul/config/kv/service-endpoints.json` only if the existing shared `IdentityService` block lacks a required non-secret property.
- Modify relevant integration startup/configuration under `tests/integration/` to preserve DocLibrary health/static access and provide test-only internal/auth configuration.
- Rebuild `src/services/ruoyu.doclibrary/wwwroot/` from the verified frontend source.
- Reconcile final behavior with the approved formal documents and remove resolved stale statements only.

---

### Task 1: Identity HTTP Adapter and JWT Validation

**Files:**
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/DocLibraryAuthenticationConstants.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityServiceOptions.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/DocLibraryCookieOptions.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationModels.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IIdentityAuthenticationService.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationService.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IIdentityTokenValidator.cs`
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityTokenValidator.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Host/Ruoyu.Study.DocLibrary.Host.csproj`
- Modify: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj`
- Test: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/IdentityAuthenticationServiceTests.cs`
- Test: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/IdentityTokenValidatorTests.cs`

**Interfaces:**
- Produces: `Task<IdentityTokenExchangeResult> PasswordGrantAsync(string username, string password, CancellationToken cancellationToken)`.
- Produces: `Task<IdentityTokenExchangeResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)`.
- Produces: `Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)`.
- Produces: `Task<ValidatedIdentityToken> ValidateTokenAsync(string accessToken, CancellationToken cancellationToken)`.
- `ValidatedIdentityToken` contains `ClaimsPrincipal Principal`, `string UserId`, `string Username`, `IReadOnlyList<string> Roles`, `long ExpiresAt`, and `bool IsAdministrator`.

- [ ] **Step 1: Add test-project access to Host and stable ASP.NET Core test dependencies**

Add a Host project reference and:

```xml
<PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="8.0.11" />
```

Add the stable authentication package to Host:

```xml
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="8.0.11" />
```

- [ ] **Step 2: Write failing Identity HTTP contract tests**

Cover password, refresh, revoke, optional paired App headers, unsuccessful Identity responses, invalid response JSON, and transport failure. The password request assertion must inspect raw JSON:

```csharp
json.RootElement.GetProperty("grantType").GetString().Should().Be("password");
json.RootElement.GetProperty("username").GetString().Should().Be("admin");
json.RootElement.GetProperty("password").GetString().Should().Be("secret");
json.RootElement.TryGetProperty("grant_type", out _).Should().BeFalse();
```

Also assert that configuring only AppId or only AppSecret throws options validation during service construction or startup.

- [ ] **Step 3: Run the HTTP adapter tests and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter FullyQualifiedName~IdentityAuthenticationServiceTests
```

Expected: FAIL because the authentication contracts and adapter do not exist.

- [ ] **Step 4: Implement the minimal Identity HTTP adapter**

Use explicit JSON names and never include secret-bearing values in logs:

```csharp
internal sealed record IdentityTokenRequest(
    [property: JsonPropertyName("grantType")] string GrantType,
    [property: JsonPropertyName("username")] string? Username = null,
    [property: JsonPropertyName("password")] string? Password = null,
    [property: JsonPropertyName("refreshToken")] string? RefreshToken = null);
```

Map Identity `Success=false` to a rejected result, malformed/success-with-empty-token responses to an invalid-response result, and network/timeouts to an unavailable result. Add both `X-Admin-AppId` and `X-Admin-AppSecret` only when both configured.

- [ ] **Step 5: Run the HTTP adapter tests and verify GREEN**

Run the command from Step 3.

Expected: PASS with all adapter contract cases green.

- [ ] **Step 6: Write failing cryptographic JWT validation tests**

Generate a fixed in-test RSA key and tokens for:

```csharp
[Theory]
[InlineData(TokenMutation.WrongSignature)]
[InlineData(TokenMutation.WrongIssuer)]
[InlineData(TokenMutation.WrongAudience)]
[InlineData(TokenMutation.Expired)]
public async Task ValidateTokenAsync_CryptographicallyInvalidToken_IsRejected(TokenMutation mutation)
{
    var token = CreateToken(mutation);

    var action = () => validator.ValidateTokenAsync(token, CancellationToken.None);

    await action.Should().ThrowAsync<SecurityTokenValidationException>();
}
```

Define `TokenMutation` and `CreateToken` in the test file using the fixed RSA key. Add cryptographically valid success cases for no role (`IsAdministrator=false`), `role=admin`, and mixed-case `role=AdMiN` (`IsAdministrator=true`). Assert the result derives identity and expiry only from validated claims/token data.

- [ ] **Step 7: Run token-validation tests and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter FullyQualifiedName~IdentityTokenValidatorTests
```

Expected: FAIL because `IdentityTokenValidator` does not exist.

- [ ] **Step 8: Implement minimal OIDC/JWKS token validation**

Fetch signing keys through `IConfigurationManager<OpenIdConnectConfiguration>`, then validate with:

```csharp
new TokenValidationParameters
{
    ValidateIssuerSigningKey = true,
    IssuerSigningKeys = configuration.SigningKeys,
    ValidateIssuer = true,
    ValidIssuer = options.Issuer,
    ValidateAudience = true,
    ValidAudience = options.Audience,
    ValidateLifetime = true,
    RequireExpirationTime = true,
    ClockSkew = TimeSpan.FromSeconds(30),
    NameClaimType = "unique_name",
    RoleClaimType = "role"
};
```

Inspect both JWT short claim names and framework claim URIs where Identity mapping requires it. Return a cryptographically validated principal even when it has no administrator role; set `IsAdministrator` only when any role claim equals `admin` with `StringComparison.OrdinalIgnoreCase`. This distinction lets login return 403 for a valid normal account while invalid token material returns 502.

- [ ] **Step 9: Run both authentication-core test classes**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter "FullyQualifiedName~IdentityAuthenticationServiceTests|FullyQualifiedName~IdentityTokenValidatorTests"
```

Expected: PASS.

- [ ] **Step 10: Commit Task 1**

```powershell
git add src/services/ruoyu.doclibrary/src/Host/Authentication src/services/ruoyu.doclibrary/src/Host/Ruoyu.Study.DocLibrary.Host.csproj src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests
git commit -m "feat(doclibrary): validate Identity admin tokens"
```

---

### Task 2: Cookie Login, Refresh, Logout, and Session Endpoints

**Files:**
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/AdminAuthEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Host/Program.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Host/appsettings.json`
- Test: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AdminAuthEndpointsTests.cs`

**Interfaces:**
- Consumes: Task 1 `IIdentityAuthenticationService` and `IIdentityTokenValidator`.
- Produces: `MapAdminAuthEndpoints(this WebApplication app)`.
- Produces: anonymous `POST /admin/auth/login`, `POST /admin/auth/refresh`, `POST /admin/auth/logout`.
- Produces: admin-protected `GET /admin/auth/session`.

- [ ] **Step 1: Write failing HTTP endpoint tests**

Build an in-memory `WebApplication` with `UseTestServer`, mocked Task 1 interfaces, and mapped auth endpoints. Cover:

```csharp
[Fact] public async Task Login_ValidAdmin_SetsTwoHttpOnlyCookiesWithoutReturningTokens()
[Fact] public async Task Login_EmptyUsernameOrPassword_Returns400()
[Fact] public async Task Login_InvalidPassword_Returns401WithoutCookies()
[Fact] public async Task Login_ValidNonAdmin_Returns403WithoutCookies()
[Fact] public async Task Login_InvalidCryptographicToken_Returns502WithoutCookies()
[Fact] public async Task Login_IdentityUnavailable_Returns502WithoutCookies()
[Fact] public async Task Login_CookieSecureEnabled_AddsSecureAttribute()
[Fact] public async Task Refresh_ValidAdmin_RotatesBothCookies()
[Fact] public async Task Refresh_InvalidToken_Returns401AndClearsCookies()
[Fact] public async Task Logout_WithRefreshCookie_RevokesAndClearsCookies()
[Fact] public async Task Logout_WhenRevokeFails_StillReturns200AndClearsCookies()
[Fact] public async Task Session_ValidAdmin_ReturnsNoTokenMaterial()
```

For successful login, assert `Set-Cookie` contains `HttpOnly`, `SameSite=Strict`, access path `/admin`, refresh path `/admin/auth`, and the JSON text contains neither access nor refresh token values.

- [ ] **Step 2: Run endpoint tests and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter FullyQualifiedName~AdminAuthEndpointsTests
```

Expected: FAIL because auth endpoints are absent.

- [ ] **Step 3: Implement minimal endpoint and cookie behavior**

Map error semantics exactly:

```csharp
return outcome switch
{
    IdentityExchangeStatus.Rejected => Results.Json(
        new { success = false, message = "Invalid username or password." },
        statusCode: StatusCodes.Status401Unauthorized),
    IdentityExchangeStatus.Unavailable => Results.Json(
        new { success = false, message = "Identity service is unavailable." },
        statusCode: StatusCodes.Status502BadGateway),
    _ => Results.Json(
        new { success = false, message = "Identity service returned an invalid token." },
        statusCode: StatusCodes.Status502BadGateway)
};
```

Normalize only the username with `Trim()`; pass the password unchanged. Validate the access token before appending either cookie. For login, a valid non-admin token returns 403; for refresh, a valid non-admin token returns 401 and clears both cookies. On any refresh failure clear both cookies. On logout, catch revoke failures, log only a generic warning, and always delete both cookies.

- [ ] **Step 4: Configure authentication services and anonymous endpoint ordering**

Bind:

```json
{
  "IdentityService": {
    "Authority": "http://localhost:5002",
    "Issuer": "QuantumZhou.Identity",
    "Audience": "QuantumZhou.microservices",
    "RequireHttpsMetadata": false,
    "AppId": "",
    "AppSecret": ""
  },
  "Authentication": {
    "CookieSecure": false
  }
}
```

Register the named Identity HttpClient, metadata manager, validator, and adapter. Place `UseAuthentication()` and `UseAuthorization()` after static files and before mapped APIs.

- [ ] **Step 5: Run endpoint tests and verify GREEN**

Run the command from Step 2.

Expected: PASS.

- [ ] **Step 6: Commit Task 2**

```powershell
git add src/services/ruoyu.doclibrary/src/Host src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AdminAuthEndpointsTests.cs
git commit -m "feat(doclibrary): add admin cookie sessions"
```

---

### Task 3: Admin Policy and QuestionBank Service-Key Boundary

**Files:**
- Create: `src/services/ruoyu.doclibrary/src/Host/Authentication/QuestionBankServiceKeyAuthenticationHandler.cs`
- Create: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocLibraryAuthorizationPolicies.cs`
- Create: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/TestAuthenticationHandler.cs`
- Create: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AuthorizationBoundaryTests.cs`
- Create: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/DocumentFileUploadAuthorizationTests.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Host/Program.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocumentFileEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocumentFileUploadEndpoint.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocumentParseEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocumentSearchEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/DocumentExportEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/QuestionBankImportEndpoints.cs`

**Interfaces:**
- Consumes: access cookie `doclibraryAccessToken` and optional `Authorization: Bearer`.
- Produces: `DocLibraryAdmin` policy.
- Produces: `QuestionBankService` authentication scheme/policy.
- Produces: service header `X-DocLibrary-Service-Key`.

- [ ] **Step 1: Write failing authorization-boundary tests**

Use a TestServer application with a deterministic test JWT scheme and the real route mappings. Assert:

```csharp
[Fact] public async Task AdminApi_Anonymous_Returns401()
[Fact] public async Task AdminApi_AuthenticatedWithoutAdminRole_Returns403()
[Fact] public async Task AdminApi_AdminRole_ReachesEndpoint()
[Fact] public async Task AdminApi_AdminAccessCookie_ReachesEndpoint()
[Fact] public async Task InternalApi_MissingOrWrongServiceKey_Returns401()
[Fact] public async Task InternalApi_CorrectServiceKey_ReachesEndpoint()
[Fact] public async Task InternalApi_AdminCookieOnly_Returns401()
[Fact] public async Task AnonymousHealthAndFallback_Return200()
```

Use a mocked parse/file service for the admin success request so reaching the actual `/admin/document-parses` handler returns 200 rather than testing a synthetic route.

Add a focused upload test whose authenticated principal has a UUID `sub`; capture the `DocumentFileModel` passed to `IDocumentFileService.CreateAsync` and assert `CreatedBy` equals that UUID. Add the compatibility case where a missing or non-UUID `sub` leaves `CreatedBy` null.

- [ ] **Step 2: Run boundary tests and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter FullyQualifiedName~AuthorizationBoundaryTests
```

Expected: FAIL because current admin endpoints are anonymous and internal service-key authentication is absent.

- [ ] **Step 3: Add JWT Bearer extraction and case-insensitive admin policy**

Configure Bearer token extraction:

```csharp
options.Events = new JwtBearerEvents
{
    OnMessageReceived = context =>
    {
        if (string.IsNullOrWhiteSpace(context.Token))
        {
            context.Token = context.Request.Cookies[
                DocLibraryAuthenticationConstants.AccessCookieName];
        }
        return Task.CompletedTask;
    }
};
```

The `DocLibraryAdmin` assertion must require an authenticated identity and a role claim equal to `admin` using `OrdinalIgnoreCase`.

- [ ] **Step 4: Implement fixed-time service-key authentication**

Fail closed when configured key or header is empty. Compare equal-length UTF-8 byte arrays only with:

```csharp
CryptographicOperations.FixedTimeEquals(
    Encoding.UTF8.GetBytes(provided),
    Encoding.UTF8.GetBytes(expected));
```

Return a service identity only on a match; do not include either value in logs or failure details.

- [ ] **Step 5: Attach policies to the real route groups**

Every `/admin/document-files`, `/admin/document-parses`, and `/admin/documents` group calls the Service-layer constant:

```csharp
.RequireAuthorization(DocLibraryAuthorizationPolicies.Admin);
```

The QuestionBank group calls:

```csharp
.RequireAuthorization(DocLibraryAuthorizationPolicies.QuestionBank);
```

- [ ] **Step 6: Record the authenticated uploader**

Read the validated user from `HttpContext.User`. Resolve `sub` first and the framework name-identifier claim as compatibility fallback:

```csharp
var subject = request.HttpContext.User.FindFirst("sub")?.Value
    ?? request.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
var createdBy = Guid.TryParse(subject, out var accountId) ? accountId : (Guid?)null;
```

Set `DocumentFileModel.CreatedBy = createdBy`; do not weaken the admin policy when the identifier is missing.

- [ ] **Step 7: Run boundary and uploader tests and verify GREEN**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter "FullyQualifiedName~AuthorizationBoundaryTests|FullyQualifiedName~DocumentFileUploadAuthorizationTests"
```

Expected: PASS with exact 401/403 separation.

- [ ] **Step 8: Commit Task 3**

```powershell
git add src/services/ruoyu.doclibrary/src/Host src/services/ruoyu.doclibrary/src/Service/Endpoints src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication
git commit -m "feat(doclibrary): separate admin and internal authorization"
```

---

### Task 4: Remove Import Status and Publish Read-Only Internal Routes

**Files:**
- Modify: `src/services/ruoyu.doclibrary/src/Service/Endpoints/QuestionBankImportEndpoints.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Domain/Services/IQuestionBankImportService.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Service/QuestionBankImportService.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Host/Program.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Database/DocLibraryDbContext.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Database/DatabaseInitializer.cs`
- Create: `src/services/ruoyu.doclibrary/src/Domain/Models/QuestionBankReadModels.cs`
- Delete: `src/services/ruoyu.doclibrary/src/Domain/Models/DocumentParseImportModel.cs`
- Delete: `src/services/ruoyu.doclibrary/src/Domain/Repositories/IDocumentParseImportRepository.cs`
- Delete: `src/services/ruoyu.doclibrary/src/Database/Entities/DocumentParseImportEntity.cs`
- Delete: `src/services/ruoyu.doclibrary/src/Database/Repositories/DocumentParseImportRepository.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/QuestionBankImportServiceTests.cs`
- Modify: `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AuthorizationBoundaryTests.cs`

**Interfaces:**
- Produces: `GET /internal/question-bank/document-parses`.
- Produces: `GET /internal/question-bank/document-parses/{parseId}/blocks`.
- Produces: `GET /internal/question-bank/images/{imageId}`.
- Changes: `GetImportableListAsync(int page, int pageSize, string? search = null)` returns every parsed record and no import fields.

- [ ] **Step 1: Rewrite service tests first for the read-only contract**

Replace import-state fixtures and writeback tests with:

```csharp
[Fact]
public async Task GetImportableListAsync_ReturnsEveryParsedRecordWithoutImportState()
{
    var (items, total) = await service.GetImportableListAsync(1, 20);
    total.Should().Be(expectedParsedCount);
    items.Should().OnlyContain(item => item.ParseId != Guid.Empty);
}
```

Retain pagination, filename search, block filtering, parse-not-found, parse-not-complete, image download, and malformed block JSON tests. Change malformed-JSON log verification to ensure the raw `blockData` value is not emitted.

- [ ] **Step 2: Add failing route-contract assertions**

Enumerate endpoint route patterns and methods, asserting all three new GETs exist and these legacy contracts do not:

```text
GET  /admin/document-parses/importable
GET  /admin/document-parses/{parseId:guid}/blocks
GET  /admin/document-parses/images/{imageId:guid}
POST /admin/document-parses/{parseId:guid}/import-status
```

- [ ] **Step 3: Run QuestionBank tests and verify RED**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release --filter "FullyQualifiedName~QuestionBankImportServiceTests|FullyQualifiedName~AuthorizationBoundaryTests"
```

Expected: FAIL because the implementation still joins/writes import state and exposes legacy routes.

- [ ] **Step 4: Remove runtime import-state code**

Change the list query to:

```csharp
var query =
    from parse in _dbContext.DocumentParses
    join file in _dbContext.DocumentFiles on parse.DocumentFileId equals file.Id
    where parse.Status == DocumentParseStatus.Parsed
    select new { parse, file };
```

Remove `includeImported`, `ImportStatus`, `ImportedAt`, `UpsertImportStatusAsync`, `ImportStatusRequest`, repository registration, DbSet, entity mapping, and initializer SQL. Delete the four obsolete runtime type files. Do not issue `DROP TABLE`.

- [ ] **Step 5: Map only the internal read routes**

Use:

```csharp
var group = app.MapGroup("/internal/question-bank")
    .RequireAuthorization(DocLibraryAuthenticationConstants.QuestionBankPolicy);

group.MapGet("/document-parses", ListImportableParses);
group.MapGet("/document-parses/{parseId:guid}/blocks", GetParseBlocks);
group.MapGet("/images/{imageId:guid}", GetImage);
```

Remove import status fields from list JSON. On malformed block JSON, log block ID/parse ID only.

- [ ] **Step 6: Run focused QuestionBank and boundary tests**

Run the command from Step 3.

Expected: PASS.

- [ ] **Step 7: Scan for forbidden active runtime references**

Run:

```powershell
rg -n "DocumentParseImport|IDocumentParseImport|includeImported|import-status|document_parse_imports" src/services/ruoyu.doclibrary/src -g "*.cs"
```

Expected: no output.

- [ ] **Step 8: Commit Task 4**

```powershell
git add -A src/services/ruoyu.doclibrary/src
git commit -m "refactor(doclibrary): make QuestionBank integration read only"
```

---

### Task 5: Frontend Session Gate and Shared HTTP Client

**Files:**
- Create: `src/services/ruoyu.doclibrary/frontend/src/services/httpClient.ts`
- Create: `src/services/ruoyu.doclibrary/frontend/src/services/authApi.ts`
- Create: `src/services/ruoyu.doclibrary/frontend/src/composables/useAdminSession.ts`
- Create: `src/services/ruoyu.doclibrary/frontend/src/views/LoginPage.vue`
- Create: `src/services/ruoyu.doclibrary/frontend/src/styles/pages/_login.scss`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/services/documentApi.ts`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/services/parseApi.ts`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/services/searchApi.ts`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/services/exportApi.ts`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/services/docApi.ts`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/App.vue`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/components/Sidebar.vue`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/components/Topbar.vue`
- Modify: `src/services/ruoyu.doclibrary/frontend/src/styles/app.scss`

**Interfaces:**
- Produces: `AdminSession { userId: string; username: string; roles: string[]; expiresAt: number }`.
- Produces: `login(username: string, password: string)`, `getSession()`, `refreshSession()`, and `logout()`.
- Produces: `setUnauthorizedHandler(handler)` and `setForbiddenHandler(handler)` for application-level state transitions.

- [ ] **Step 1: Create the shared Axios client**

Use one instance:

```ts
export const httpClient = axios.create({
  timeout: 30000,
  withCredentials: true,
})
```

The response interceptor skips refresh for `/admin/auth/login`, `/admin/auth/refresh`, `/admin/auth/logout`, and `/admin/auth/session`. For any other 401, use one module-level `refreshPromise`; mark the original request with `_doclibraryRetried = true`, await refresh, then retry once. A 403 calls the forbidden handler and is never retried.

- [ ] **Step 2: Add typed authentication API and session state**

Define responses without token fields:

```ts
export interface AdminSession {
  userId: string
  username: string
  roles: string[]
  expiresAt: number
}
```

`useAdminSession` exposes `status: 'checking' | 'anonymous' | 'authenticated' | 'forbidden'`, the current session, a generic error, and actions `initialize`, `signIn`, and `signOut`.

- [ ] **Step 3: Replace all domain-local Axios instances**

Replace each `import axios from 'axios'` plus local `axios.create` with:

```ts
import { httpClient } from './httpClient'
```

Keep all public function signatures and existing timeout behavior through the shared client.

- [ ] **Step 4: Build the login UI and protected shell**

`App.vue` must render:

```vue
<LoginPage
  v-if="sessionState.status !== 'authenticated'"
  :checking="sessionState.status === 'checking'"
  :forbidden="sessionState.status === 'forbidden'"
  :error="sessionState.error"
  @submit="sessionState.signIn"
/>
```

Only mount data-fetching admin views after authentication. `LoginPage.vue` contains unfilled username/password fields, disables submit while pending, and renders only the backend's generic messages.

- [ ] **Step 5: Display the validated user and logout control**

Pass `session.username` into `Sidebar` and remove hardcoded `admin`. Add a Topbar logout button emitting `logout`; `App.vue` awaits `signOut()` and immediately returns to the login page even if the revoke call fails.

- [ ] **Step 6: Add scoped login styles**

Import `_login.scss` from the existing SCSS aggregate. Use existing color, surface, border, shadow, and spacing tokens. Do not add a UI or icon dependency.

- [ ] **Step 7: Run the frontend build**

Run:

```powershell
Push-Location src/services/ruoyu.doclibrary/frontend
npm run build
Pop-Location
```

Expected: `vue-tsc -b` and Vite both exit 0 with no TypeScript errors.

- [ ] **Step 8: Scan for browser token storage and hardcoded credentials**

Run:

```powershell
rg -n "localStorage|sessionStorage|accessToken|refreshToken|password\\s*[:=]\\s*['\"]|name\">admin" src/services/ruoyu.doclibrary/frontend/src
```

Expected: no token storage or hardcoded credentials; allowed matches are typed password form bindings only.

- [ ] **Step 9: Commit Task 5**

```powershell
git add src/services/ruoyu.doclibrary/frontend
git commit -m "feat(doclibrary): add Identity admin login UI"
```

---

### Task 6: Deployment Configuration and Built Static Assets

**Files:**
- Modify: `src/services/ruoyu.doclibrary/start.sh`
- Modify: `src/services/ruoyu.doclibrary/wwwroot/index.html`
- Replace generated files under: `src/services/ruoyu.doclibrary/wwwroot/assets/`
- Potentially modify: `script/env-script/06-consul/config/kv/service-endpoints.json`
- Modify relevant test startup files under: `tests/integration/`

**Interfaces:**
- Consumes environment: `IDENTITY_AUTHORITY`, optional paired `IDENTITY_APP_ID`/`IDENTITY_APP_SECRET`, `DOCLIBRARY_COOKIE_SECURE`, and `DOCLIBRARY_QUESTIONBANK_KEY`.
- Produces container configuration: `IdentityService__Authority`, optional App credentials, `Authentication__CookieSecure`, and `InternalAuth__QuestionBankKey`.

- [ ] **Step 1: Update deployment injection without secret defaults**

Read values from the deploy environment:

```bash
IDENTITY_AUTHORITY="${IDENTITY_AUTHORITY:-http://ruoyu-identity:5002}"
IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"
DOCLIBRARY_COOKIE_SECURE="${DOCLIBRARY_COOKIE_SECURE:-false}"
DOCLIBRARY_QUESTIONBANK_KEY="${DOCLIBRARY_QUESTIONBANK_KEY:-}"
```

Fail startup when exactly one Identity App credential is set or when the QuestionBank key is empty. Pass values to `docker run` without echoing them.

- [ ] **Step 2: Preserve shared non-secret Identity configuration**

Reuse the existing Consul `IdentityService.Authority`, `Audience`, and `RequireHttpsMetadata` values. Add `Issuer` only if needed to make the desired default explicit; do not place AppSecret or service keys in Consul seed files committed to the repository.

- [ ] **Step 3: Update integration startup fixtures**

Provide test-only values through process/container environment, keep `/health` anonymous, and update any QuestionBank caller fixture to use:

```http
X-DocLibrary-Service-Key: <test-only value>
```

Do not add an import-status callback.

- [ ] **Step 4: Rebuild and copy the frontend output**

Run:

```powershell
Push-Location src/services/ruoyu.doclibrary/frontend
npm run build
Copy-Item -Recurse -Force wwwroot\* ..\wwwroot\
Pop-Location
```

Before replacing generated assets, verify both resolved source and destination paths are inside `D:\Code\Ruoyu.Study\src\services\ruoyu.doclibrary`.

- [ ] **Step 5: Verify Docker build context**

Run:

```powershell
docker build -f src/services/ruoyu.doclibrary/src/Host/Dockerfile -t ruoyu.doclibrary:auth-test .
```

Expected: frontend and backend build stages complete and the final image is created. If Docker is unavailable, record the exact limitation without claiming success.

- [ ] **Step 6: Commit Task 6**

```powershell
git add src/services/ruoyu.doclibrary/start.sh src/services/ruoyu.doclibrary/wwwroot script/env-script/06-consul/config/kv/service-endpoints.json tests/integration
git commit -m "chore(doclibrary): configure authenticated deployment"
```

---

### Task 7: Full Regression, Security Scan, and Documentation Reconciliation

**Files:**
- Modify only if implementation facts require correction: `src/services/ruoyu.doclibrary/docs/`
- Modify only if repository-level structure/facts changed: `PROJECT.md`
- Modify only for still-unresolved human action: `src/services/ruoyu.doclibrary/docs/HumanReview.md`

**Interfaces:**
- Consumes: all earlier tasks.
- Produces: fresh build/test/security evidence and formal-document consistency.

- [ ] **Step 1: Run DocLibrary backend tests**

Run:

```powershell
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj --configuration Release
```

Expected: all tests pass, 0 failed.

- [ ] **Step 2: Build the DocLibrary solution**

Run:

```powershell
dotnet build src/services/ruoyu.doclibrary/src/Ruoyu.Study.DocLibrary.sln --configuration Release
```

Expected: build succeeds with 0 errors and 0 warnings.

- [ ] **Step 3: Re-run the frontend build**

Run:

```powershell
Push-Location src/services/ruoyu.doclibrary/frontend
npm run build
Pop-Location
```

Expected: exit 0.

- [ ] **Step 4: Run the repository pre-commit suite including frontend builds**

Run from a Bash-capable shell:

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e
```

Expected: compilation, unit tests, integration checks selected by the script, and frontend builds pass. Report unrelated pre-existing failures separately with their exact command/output.

- [ ] **Step 5: Run focused security and route scans**

Run:

```powershell
rg -n "AllowAnonymous|RequireAuthorization|MapGroup\\(" src/services/ruoyu.doclibrary/src -g "*.cs"
rg -n "password|AccessToken|RefreshToken|AppSecret|QuestionBankKey" src/services/ruoyu.doclibrary/src/Host -g "*.cs"
rg -n "/admin/document-parses/importable|import-status|includeImported" src/services/ruoyu.doclibrary frontend tests -g "*.cs" -g "*.ts" -g "*.vue" -g "*.md"
```

Inspect every match. Confirm anonymous access is limited to the approved endpoints/assets, secret-bearing properties are never logged, and legacy active API references are absent. Formal documentation may mention removed legacy behavior explicitly.

- [ ] **Step 6: Perform live Identity smoke verification when dependencies are available**

With Identity, DocLibrary, PostgreSQL, OSS, and OpenSearch running, execute the Cookie flow from `src/services/ruoyu.doclibrary/docs/development/verification.md`:

1. Anonymous management API returns 401.
2. Wrong password returns 401.
3. Normal Identity user login returns 403.
4. Bootstrap admin login returns 200 and two HttpOnly cookies.
5. Cookie-authenticated management read and write operations succeed.
6. Refresh rotates cookies.
7. Logout clears cookies; the next management call returns 401.
8. Internal GET returns 401 without the service key and succeeds with it.

Record exact unavailable infrastructure rather than synthesizing results.

- [ ] **Step 7: Reconcile formal documents and HumanReview**

Compare implementation against every row in:

```text
docs/modules/AdminAuthentication/02-SPEC.md
docs/modules/AdminAuthentication/05-TESTS.md
docs/modules/QuestionBankImport/02-SPEC.md
docs/development/Deployment.md
docs/development/verification.md
frontend/docs/frontend-spec.md
```

Correct only factual drift. Do not add a completion diary. Preserve unrelated approved HumanReview work; add an item only for a real external deployment decision or missing credential that cannot be resolved in code.

- [ ] **Step 8: Review the complete diff**

Run:

```powershell
git diff --check
git status --short
git diff --stat
git diff
```

Expected: no whitespace errors, no unrelated edits, no generated secrets, and every requested behavior mapped to code/tests/docs.

- [ ] **Step 9: Commit final reconciliation**

```powershell
git add PROJECT.md src/services/ruoyu.doclibrary tests/integration script/env-script/06-consul/config/kv/service-endpoints.json
git commit -m "test(doclibrary): verify admin authentication flow"
```

- [ ] **Step 10: Request focused code review**

Review the full implementation range against:

```text
src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/02-SPEC.md
src/services/ruoyu.doclibrary/docs/modules/QuestionBankImport/02-SPEC.md
```

Fix all Critical and Important findings using a new failing regression test before implementation changes, then rerun Steps 1–5.
