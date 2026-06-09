# SubmitMistakeUpload — 设计说明

## 目录位置

```text
backend/ruoyu.student/docs/Integration/Mistake/SubmitMistakeUpload/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`ruoyu.student`
- 被调用方：`ruoyu.mistake`
- 触发者：`UploadAnalysisWorker`
- 协议：gRPC

## 推荐实现边界

- `UploadAnalysisWorker` 负责逐组调度
- `IMistakeSubmitter` 负责抽象提交能力
- `GrpcMistakeSubmitter` 负责组装 RPC 请求
- `ruoyu.mistake` 负责真正创建错题条目

## 请求要素

- `studentId`
- `subject`
- `grade`
- `imagePaths`
- `comments`
- `sourceUploadId`

## 数据流

1. Worker 获取一条上传记录的分析分组结果
2. Worker 针对每个分组调用 `IMistakeSubmitter`
3. gRPC 客户端构造 `SubmitMistakeUploadRequest`
4. mistake 服务依据 `sourceUploadId` 执行幂等创建
5. mistake 返回 `created_item_ids`
6. Worker 记录成功或失败结果

## 错误处理

- gRPC 异常：抛给 Worker 记录并决定是否重试
- 业务失败：按单分组记失败，不阻断其他分组
- 空 comments：转换为空字符串

## 边界决策

- 不要求 student 与 mistake 之间的分布式事务
- 幂等主责在 mistake 侧，不在 student 侧重复实现一套冲突检测
- student 只提交必要上下文，不复制保存 mistake 主数据
