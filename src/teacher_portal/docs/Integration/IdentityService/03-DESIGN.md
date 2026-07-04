# Identity Service 集成 — 设计说明

## 代码文件

```
backend/Controllers/AuthController.cs   # SmsLogin, Sso, Callback (HTTP 调用 Identity /api/auth/token)
backend/Controllers/AdminController.cs  # SearchUsers, BatchGetUsers (HTTP 调用 Identity /api/gateway/*)
backend/Program.cs                      # AddHttpClient("IdentityService")
```

## HTTP 客户端注册

```csharp
builder.Services.AddHttpClient("IdentityService", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
```

## HTTP 调用模式

```csharp
// 通过 IHttpClientFactory 创建客户端，附加 X-Admin-AppId / X-Admin-AppSecret 请求头
var client = _httpClientFactory.CreateClient("IdentityService");
var url = $"{authority.TrimEnd('/')}/api/auth/token";
var request = new HttpRequestMessage(HttpMethod.Post, url);
request.Headers.Add("X-Admin-AppId", appId);
request.Headers.Add("X-Admin-AppSecret", appSecret);
request.Content = JsonContent.Create(payload);
var response = await client.SendAsync(request);
var result = await response.Content.ReadFromJsonAsync<IdentityTokenResponse>();
```
