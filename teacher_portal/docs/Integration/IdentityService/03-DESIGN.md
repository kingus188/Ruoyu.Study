# Identity Service 集成 — 设计说明

## 代码文件

```
backend/Controllers/AuthController.cs   # GetToken, Callback
backend/Controllers/AdminController.cs  # SearchUsers, BatchGetUsers
backend/Program.cs                      # AddGrpcClient<AuthGrpcService.AuthGrpcServiceClient>
```

## gRPC 客户端注册

```csharp
builder.Services.AddGrpcClient<AuthGrpcService.AuthGrpcServiceClient>(...)
    .ConfigureChannel(o => { ... });
```

## HTTP 客户端使用

```csharp
// 直接使用 HttpClient 调用 IdentityService:Authority
var response = await _httpClient.GetAsync($"{_authority}/api/gateway/users/search?keyword=...");
```
