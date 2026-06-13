# Agent Review Notes

## 1. 仍需人工审核事项

### REVIEW-01: SmsValidator 硬编码 bypass code

- **问题描述**：`SmsValidator.ValidateAsync` 中硬编码了 bypass code `"666666"`，任何使用该验证码的请求都会直接通过验证，跳过 OTP 验证
- **已查阅的代码/配置/测试证据**：
  - `backend/Domain/Validators/SmsValidator.cs`：`const string bypassCode = "666666"; var verified = request.Code == bypassCode;`
  - 未找到任何配置项控制此行为
  - 未找到测试覆盖此 bypass 逻辑
- **为什么仍无法完全确认**：无法确定这是开发调试用的临时代码还是有意为之的测试入口
- **建议人工如何复核**：确认 bypass code 的用途；如果是调试遗留，应移除或改为可配置项

### REVIEW-02: GatewayValidationService 返回空 AccountEntity

- **问题描述**：`GatewayValidationService.ValidateAsync` 成功时返回 `ValidationResult.Success(new AccountEntity { Id = Guid.Empty }, "Gateway")`
- **已查阅的代码/配置/测试证据**：
  - `backend/Domain/Services/GatewayValidationService.cs`
  - `AuthServiceImpl.ValidateGatewayAsync` 仅检查 `appValidation.IsSuccess`，不使用返回的 Account
- **为什么仍无法完全确认**：网关验证的语义是验证应用身份而非用户身份，返回空 AccountEntity 是为了复用 ValidationResult 类型
- **建议人工如何复核**：考虑是否应引入专用的 GatewayValidationResult 类型

### REVIEW-03: RegisterCallback 未验证 CallbackUrl 格式

- **问题描述**：`AuthServiceImpl.RegisterCallback` 未调用 `CallbackUrlValidator.Validate()`，而 `CallbackService.FetchExternalClaimsAsync` 在实际回调时会验证 URL
- **已查阅的代码/配置/测试证据**：
  - `backend/Service/AuthServiceImpl.cs`：RegisterCallback 方法无 URL 验证
  - `backend/Domain/CallbackService.cs`：CallbackService 在回调时验证 URL
- **为什么仍无法完全确认**：可能是设计选择（注册时不限制，使用时才验证），也可能是遗漏
- **建议人工如何复核**：确认是否应在注册时就验证 CallbackUrl 格式

### REVIEW-04: AdminController 和 GatewayController 内存分页

- **问题描述**：先 `ToListAsync()` 加载到内存，再在内存中分页
- **已查阅的代码/配置/测试证据**：
  - `backend/Host/Controllers/AdminController.cs`
  - `backend/Host/Controllers/GatewayController.cs`
  - 原因是 EF Core 不支持在 Select 中嵌套子查询后分页
- **为什么仍无法完全确认**：当前数据量可能不大，但大数据量下会有性能问题
- **建议人工如何复核**：评估当前数据量是否需要优化为数据库层面分页

### REVIEW-05: Database.md 处置

- **问题描述**：`docs/Database.md` 已添加过时声明，但仍保留在根目录
- **已查阅的代码/配置/测试证据**：`docs/Database.md` 与 `docs/database/` 目录内容重复且过时
- **建议人工如何复核**：确认是否直接删除 `docs/Database.md`，或继续保留带过时声明

### REVIEW-06: appsettings.json 中 AdminBootstrap 密码硬编码

- **问题描述**：`appsettings.json` 中 `AdminBootstrap:Password` 默认值为 `Admin@2026`，明文存储在配置文件中
- **已查阅的代码/配置/测试证据**：`backend/Host/appsettings.json`
- **为什么仍无法完全确认**：可能是开发环境默认值，生产环境应通过环境变量覆盖
- **建议人工如何复核**：确认生产环境是否通过环境变量或 secrets 管理覆盖此值

### REVIEW-07: Teacher Portal 测试应用硬编码

- **问题描述**：`Program.cs` 中硬编码了 Teacher Portal 测试应用的 AppId 和 AppSecret，在每次启动时检查并创建
- **已查阅的代码/配置/测试证据**：`backend/Host/Program.cs` 中 `teacherAppId = "a6eab9bd87404c0ababc910114d11a62"` 和 `teacherAppSecret = "cGzoAwXaP+PahtD3qXYVY75IJiPWtfbt/4SIt+WrKoQ="`
- **为什么仍无法完全确认**：可能是开发/测试环境的便利代码，生产环境不应包含
- **建议人工如何复核**：确认是否应将测试应用初始化移至迁移脚本或管理 API，避免硬编码在启动代码中

## 2. 风险与人工后续建议

- 优先确认 REVIEW-01、REVIEW-06、REVIEW-07 这三项安全相关问题，避免调试入口或默认密钥误入生产。
- REVIEW-04 属于容量增长后的性能风险，可结合当前真实数据量决定是否进入优化排期。
- REVIEW-05 属于文档遗留清理项，若确认 `docs/Database.md` 已无保留价值，可直接删除并仅保留 `docs/database/`。
