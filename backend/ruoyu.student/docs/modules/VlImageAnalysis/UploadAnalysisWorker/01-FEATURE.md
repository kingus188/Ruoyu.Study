# 上传分析后台 Worker (UploadAnalysisWorker)

## 功能名称和一句话概括

上传分析后台 Worker — 作为 BackgroundService 后台消费上传分析队列，调用 VL 分析器识别图片分组，提交错题到 Mistake 服务，并管理记录状态流转（Pending → Processing → UnderReview/Failed）。

## 核心用户故事

1. **系统自动处理上传分析**：作为学生上传系统，当图片上传入队后，Worker 自动消费队列、调用分析器、提交错题，无需人工干预即可完成从上传到错题创建的全流程。

2. **异常不影响其他记录**：作为运维人员，我希望单条记录的分析失败不会影响队列中其他记录的处理，确保系统整体可用性。

## 关键验收条件摘要

- AC-1：Worker 启动时自动恢复 Processing 状态的残留记录（重置为 Pending）和 Pending 状态的记录（重新入队）。
- AC-2：每条记录处理前先标记为 Processing，处理完成后标记为 UnderReview，异常时标记为 Failed。
- AC-3：当 `VlAnalyzerOptions.IsConfigured=false` 时，直接标记为 UnderReview，不调用分析器。
- AC-4：分析成功且有分组时，逐组调用 `IMistakeSubmitter.SubmitMistakeUploadAsync` 提交错题。
- AC-5：Mistake 提交失败时记录错误日志但不影响记录标记为 UnderReview。
- AC-6：单条记录处理异常被捕获，不影响后续记录处理。
- AC-7：Worker 仅在 PostgreSQL 环境中启用，SQLite 环境不注册。

## 明确列出"范围外"（不做什么）

- 不实现 VL 分析逻辑（由 IUploadAnalyzer 负责）。
- 不实现错题创建逻辑（由 Mistake 服务负责）。
- 不实现手动触发分析（由 ManualAnalyze 的 gRPC API 负责）。
- 不实现前端 UI 组件与交互细节。
- 不实现队列持久化（当前使用内存 Channel，进程重启后队列丢失，由启动恢复机制补偿）。

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 命名约定、日志安全与代码风格
