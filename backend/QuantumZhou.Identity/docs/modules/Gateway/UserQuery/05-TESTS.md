# 网关用户查询 — 测试计划 (TESTS)

测试工具：xUnit + Moq
现有测试文件：test/Domain/Services/GatewayValidationServiceTests.cs

## 单元测试

### UT-01 GatewayValidationService 有效凭证

- **Given** 有效的 AppId 和 AppSecret
- **When** 调用 ValidateAsync
- **Then** 返回 IsSuccess=true

### UT-02 GatewayValidationService 无效凭证

- **Given** 无效的 AppId 或 AppSecret
- **When** 调用 ValidateAsync
- **Then** 返回 IsSuccess=false

## 遗漏的测试场景

- GatewayController 端到端测试 [待补充]
