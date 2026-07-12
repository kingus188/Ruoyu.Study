# HumanReview — ruoyu.homework

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P1 — 应尽快修复

### HR-01: 中文异常消息

- **问题**：HomeworkDomainService.cs、NormalHttpEndpoints.cs 中异常消息使用中文
- **A** (推荐)：统一改为英文，中文仅保留用户可见的 DisplayNames
- **B**：保持中文，在规范中允许 HTTP 错误消息使用中文
- **C**：暂不处理，不影响功能
- **批复**：C — 代码规范类，不影响功能正确性

### HR-02: 单文件包含多个类型

- **问题**：HomeworkModel.cs、HomeworkDomainService.cs 一个文件定义多个类型
- **A** (推荐)：每个类型拆分到独立文件，遵循 C# 约定
- **B**：按功能分组，每组一个文件
- **C**：暂不处理，不影响功能
- **批复**：C — 代码卫生类，不影响功能正确性

### HR-03: Guid.Parse 无 try-catch

- **问题**：多处使用 Guid.Parse 解析 ID，非法 ID 导致未处理异常
- **A** (推荐)：使用 Guid.TryParse，失败返回 400 Bad Request
- **B**：添加全局异常中间件统一处理
- **C**：暂不处理，当前调用方传值规范
- **批复**：C — 当前调用方传值规范

### HR-04: UpdateHomework Subject > 0 条件阻止设为 0

- **问题**：HomeworkDomainService.cs UpdateHomework 使用 `subject > 0` 判断是否更新，导致无法将 Subject 设为 0
- **A** (推荐)：改用 nullable int 参数，null 表示不更新，0 表示清零
- **B**：使用 HasSubject 标志位区分"未传"和"传了0"
- **C**：暂不处理，当前业务无清零需求
- **批复**：C — 当前业务无清零需求

### HR-05: GetHomework 授权检查不完整

- **问题**：NormalHttpEndpoints.cs GetAsync 仅在 studentId 非空时校验归属，未强制要求身份
- **A** (推荐)：强制要求从 JWT 解析 studentId，确保只能访问自己的作业
- **B**：在 HTTP 中间件层统一校验调用方身份
- **C**：暂不处理，当前仅内网调用
- **批复**：C — 当前仅内网调用
