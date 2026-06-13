# DispatchToHomework — 设计说明

## 目录位置

```text
src/services/ruoyu.student/docs/Integration/Homework/DispatchToHomework/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`ruoyu.student`
- 被调用方：`ruoyu.homework`
- 触发者：`GrpcUploadDispatcher`
- 协议：gRPC

## 推荐实现边界

- `GrpcUploadDispatcher` 负责组装请求和调用
- `IUploadDispatcher` 负责抽象分发能力
- `ruoyu.homework` 负责真正创建作业条目

## 请求要素

- `studentId`
- `subject`
- `grade`
- `imagePaths`
- `comments`

## 健康检查

- 使用 HTTP GET 请求检测 homework 服务是否可用
- HTTP 地址为 gRPC 地址的端口回退：gRPC 端口 5008 对应 HTTP 端口 5009
- 超时 3 秒，失败返回 false，不抛异常

## 数据流

1. Worker 或其他触发方获取上传记录的分析分组结果
2. 判断 homework 服务是否可用（健康检查）
3. 若可用，调用 `IUploadDispatcher.DispatchToHomeworkAsync`
4. gRPC 客户端构造 `CreateHomeworkRequest`
5. homework 服务创建作业条目
6. homework 返回 `CreateHomeworkResponse`
7. Dispatcher 记录成功或失败日志

## 错误处理

- gRPC 异常：捕获并记录日志，返回 false
- 业务失败（success=false）：记录 warning 日志，返回 false
- 服务不可用：跳过调用，返回 false
- 空 comments：转换为空字符串

## 边界决策

- 不要求 student 与 homework 之间的分布式事务
- homework 主数据归 homework 侧
- student 只提交必要上下文，不复制保存 homework 主数据
- 分发失败不影响错题提交链路
