# 错题服务集成 (MistakeIntegration)

## 功能名称和一句话概括

错题服务集成 — VL 图片分析完成后，通过 gRPC 客户端将分组结果逐组提交到 Mistake 服务创建错题条目，每个分组对应一道独立的错题。

## 核心用户故事

1. **系统自动创建错题**：作为学生上传系统，当 VL 分析完成并得到分组结果后，自动将每个分组提交到 Mistake 服务创建错题条目，无需人工干预即可完成从分析到错题创建的闭环。

2. **一个上传记录对应多道错题**：作为学生，当我上传包含多张不同错题图片的记录时，VL 分析器会按题目分组，每组创建一个独立的错题条目，这些错题条目共享同一个 source_upload_id。

## 关键验收条件摘要

- AC-1：通过 `IMistakeSubmitter.SubmitMistakeUploadAsync` 接口提交错题，参数包含 `studentId`、`subject`、`grade`、`imagePaths`、`comments`、`sourceUploadId`。
- AC-2：实现类 `GrpcMistakeSubmitter` 通过 gRPC 客户端调用 Mistake 服务的 `SubmitMistakeUpload` RPC。
- AC-3：每个分组独立提交，每次调用创建一个新的错题条目，同一 `sourceUploadId` 可对应多个错题条目。
- AC-4：gRPC 调用失败时抛出异常，由 Worker 捕获并记录日志。
- AC-5：一个分组提交失败不影响其他分组的提交。

## 明确列出"范围外"（不做什么）

- 不实现 Mistake 服务端的错题创建逻辑（由 ruoyu.mistake 项目负责）。
- 不实现错题的查询、审核、删除等操作（由 Mistake 服务其他 RPC 负责）。
- 不实现前端 UI 组件与交互细节。
- 不实现客户端重试逻辑（由 Worker 层决定是否重试）。
- 不实现 gRPC 通道配置与负载均衡（由 DI 注册时配置）。

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 命名约定、日志安全与代码风格
