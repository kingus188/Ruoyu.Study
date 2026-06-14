# OSS Nginx 代理暴露方案 Spec

## Why

当前 presigned URL 指向 Docker 内部地址 `ruoyu-seaweedfs:8333`，浏览器无法直接访问。需要通过 Nginx 代理将 OSS 端点暴露给前端，且不新增子域名和证书。

## What Changes

- **S3OssService 新增 `PublicEndpoint` 配置**：`GetPresignedUrlAsync` 返回的 URL 主机替换为公网可达地址
- **User Portal Nginx 新增 `/oss/` location**：代理到 SeaweedFS，设置正确的 Host 头保证签名验证通过
- **Teacher Portal Nginx 新增 `/oss/` location**：同上
- **Admin Portal 新增 Nginx 容器**：当前无 Nginx（Kestrel 直接服务），需新增 Nginx 容器并添加 `/oss/` 代理
- **各服务 appsettings.json 新增 `PublicEndpoint` 配置项**

## Impact

- Affected code: `S3OssService.cs`、`OssOptions`、各服务 `appsettings.json`
- Affected infra: User Portal Nginx 配置、Teacher Portal Nginx 配置、Admin Portal 部署方式
- Affected specs: `oss-path-autonomy`（presigned URL 生成逻辑变更）

## ADDED Requirements

### Requirement: S3OssService PublicEndpoint 主机替换

S3OssService SHALL 支持 `PublicEndpoint` 配置，在生成 presigned URL 时将内部主机替换为公网可达地址。

#### Scenario: 配置了 PublicEndpoint 时替换主机
- **WHEN** `OssOptions.PublicEndpoint` 设置为 `https://ry.zhoufan.asia/oss`
- **AND** 调用 `GetPresignedUrlAsync("uploads/2025/06/abc.jpg")`
- **THEN** 返回的 URL 为 `https://ry.zhoufan.asia/oss/ruoyu-study/uploads/2025/06/abc.jpg?X-Amz-Algorithm=...&X-Amz-Signature=...`
- **AND** 签名参数与内部 URL 完全一致（签名基于内部 host 和原始 path 生成，仅替换主机部分）

#### Scenario: 未配置 PublicEndpoint 时保持原行为
- **WHEN** `OssOptions.PublicEndpoint` 为 null 或空
- **THEN** `GetPresignedUrlAsync` 返回原始内部 URL，行为不变

#### Scenario: GetPresignedUrlsAsync 批量替换
- **WHEN** 调用 `GetPresignedUrlsAsync` 批量获取 presigned URL
- **THEN** 每个 URL 均应用 PublicEndpoint 主机替换

### Requirement: Nginx `/oss/` 代理到 SeaweedFS

User Portal 和 Teacher Portal 的 Nginx SHALL 新增 `/oss/` location，将请求代理到 SeaweedFS S3 端点。

#### Scenario: 浏览器请求 `/oss/` 路径
- **WHEN** 浏览器请求 `https://ry.zhoufan.asia/oss/ruoyu-study/uploads/abc.jpg?签名参数`
- **THEN** Nginx 将请求代理到 `http://ruoyu-seaweedfs:8333/ruoyu-study/uploads/abc.jpg?签名参数`
- **AND** 设置 `Host` 头为 `ruoyu-seaweedfs:8333`（与签名中的 host 一致）
- **AND** SeaweedFS 签名验证通过，返回图片

#### Scenario: 路径映射规则
- **WHEN** 请求路径为 `/oss/{rest}`
- **THEN** 代理到 `http://ruoyu-seaweedfs:8333/{rest}`（strip `/oss/` 前缀）

#### Scenario: 缓存策略
- **WHEN** SeaweedFS 返回 200
- **THEN** Nginx 添加 `Cache-Control: public, max-age=3600` 响应头
- **AND** 对 4xx/5xx 响应不缓存

### Requirement: Admin Portal Nginx 化

Admin Portal SHALL 新增 Nginx 容器作为前端服务器和反向代理，与 User/Teacher Portal 架构统一。

#### Scenario: Admin Portal Nginx 代理 OSS
- **WHEN** 浏览器请求 Admin Portal 的 `/oss/` 路径
- **THEN** Nginx 代理到 SeaweedFS，行为与 User/Teacher Portal 一致

#### Scenario: Admin Portal Nginx 代理 API
- **WHEN** 浏览器请求 Admin Portal 的 `/api/` 路径
- **THEN** Nginx 代理到 Admin Portal 后端（Kestrel）

## MODIFIED Requirements

### Requirement: OssOptions 新增 PublicEndpoint 字段

`OssOptions` 类 SHALL 新增 `PublicEndpoint` 属性：

```csharp
public class OssOptions
{
    public string Endpoint { get; set; } = "localhost:8333";
    public string AccessKey { get; set; } = "seaweedfs_admin";
    public string SecretKey { get; set; } = "seaweedfs_admin";
    public string BucketName { get; set; } = "ruoyu-study";
    public bool IsSecure { get; set; } = false;
    public string? PublicEndpoint { get; set; }  // 新增：公网可达的 OSS 代理地址
}
```

### Requirement: S3OssService 构造函数接受 PublicEndpoint

`S3OssService` 构造函数 SHALL 接受 `publicEndpoint` 参数，并在 `GetPresignedUrlAsync` / `GetPresignedUrlsAsync` 中使用。

## REMOVED Requirements

无删除项。
