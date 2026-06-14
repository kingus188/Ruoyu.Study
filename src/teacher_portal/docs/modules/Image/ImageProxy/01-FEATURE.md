# 图片代理 (ImageProxy)

## 核心用户故事

> 作为教师，我希望查看错题图片及其缩略图，以便高效浏览和审核错题。

## 功能名称和一句话概括

图片代理：通过 gRPC 获取预签名 URL 并 302 重定向到 OSS/CDN，支持多种尺寸。

## 补充约束

- AllowAnonymous 访问（无需认证）
- 路径安全检查：禁止 ".."、绝对路径
- 根据路径前缀路由到不同 gRPC 服务：`mistakes/` → Mistake Service，其他 → Student Service
- 返回 302 重定向到预签名 URL，BFF 不缓存图片数据
- 缩略图由后端服务在 `GetPresignedUrl` 中通过 size 参数处理
- 预签名 URL 默认有效期 3600 秒

## 关键验收条件摘要

1. [ ] 指定路径的图片存在时返回 302 重定向到预签名 URL
2. [ ] 指定 size 参数时传递给后端服务处理缩略图
3. [ ] 路径包含 `..` 或绝对路径时返回 400
4. [ ] 路径以 `mistakes/` 开头时调用 Mistake gRPC GetPresignedUrl
5. [ ] 其他路径调用 Student gRPC GetPresignedUrl
6. [ ] gRPC 调用失败时返回 502 Bad Gateway

## 明确列出"范围外"

- 不处理图片上传
- 不处理图片删除
- 不处理缩略图生成（由后端服务在 GetPresignedUrl 中处理）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
