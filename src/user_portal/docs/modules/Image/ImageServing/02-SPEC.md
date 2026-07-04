# 图片查看 — 详细需求规格 (SPEC)

> **Portal 特有逻辑**：本模块（`GET /api/image` 图片代理，302 重定向到预签名 URL）为 user_portal 本地 ImageController，不属于共享库。共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 不提供图片代理端点（详见 [common BFF 共享库文档 — MistakeUploadBff](../../../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md) 注释），各 Portal 本地实现图片代理，待后续收敛。

## 功能概述和用户故事

作为前端应用，我希望按不同尺寸获取图片，以便优化加载体验和带宽使用。

补充约束：BFF 层不持有 OSS 凭证，通过 gRPC 获取预签名 URL 后 302 重定向。

## 功能要求清单

- [ ] FR-01：根据路径前缀路由到对应 gRPC 服务获取预签名 URL
- [ ] FR-02：返回 302 重定向到预签名 URL
- [ ] FR-03：路径安全校验
- [ ] FR-04：支持 size 参数传递给后端服务

## 详细的验收标准

### AC-FR-01：路径路由

- **Given** path 以 `mistakes/` 开头
- **When** 调用 GET /api/image?path=mistakes/xxx.jpg
- **Then** 调用 MistakeGrpcService.GetPresignedUrl，返回 302 重定向

- **Given** path 不以 `mistakes/` 开头
- **When** 调用 GET /api/image?path=uploads/xxx.jpg
- **Then** 调用 StudentLearningGrpcService.GetPresignedUrl，返回 302 重定向

### AC-FR-02：302 重定向

- **Given** gRPC GetPresignedUrl 返回有效 URL
- **When** 调用 GET /api/image?path={path}
- **Then** 返回 302，Location 头指向预签名 URL

- **Given** gRPC 调用失败（RpcException）
- **When** 调用 GET /api/image?path={path}
- **Then** 返回 502 Bad Gateway

### AC-FR-03：路径安全校验

- **Given** path 包含 ".."
- **When** 调用 GET /api/image?path=../secret
- **Then** 返回 400，"非法路径"

- **Given** path 以 "/" 或 "\\" 开头
- **When** 调用 GET /api/image?path=/etc/passwd
- **Then** 返回 400，"非法路径"

- **Given** path 为空或缺失
- **When** 调用 GET /api/image
- **Then** 返回 400，"缺少图片路径"

### AC-FR-04：size 参数

- **Given** 请求包含 size 参数（full/small/thumbnail/medium）
- **When** 调用 GET /api/image?path={path}&size=small
- **Then** 将 size 参数传递给 Student gRPC GetPresignedUrl，由后端服务处理缩略图

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 路径遍历防护；BFF 不持有 OSS 凭证 |
| 性能 | 302 重定向减少 BFF 带宽消耗；预签名 URL 有效期 3600s |
| 可靠性 | gRPC 异常时返回 502，不暴露内部错误 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：路径遍历、缺少路径、gRPC 调用失败、路径前缀路由
