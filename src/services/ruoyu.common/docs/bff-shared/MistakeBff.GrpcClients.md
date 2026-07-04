# MistakeBff.GrpcClients — gRPC Client 共享库

路径：`src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/`

引用方：`MistakeReviewBff.Shared`、`MistakeUploadBff.Shared`（不直接被 Portal 引用）

## 存在原因

`MistakeReviewBff.Shared` 和 `MistakeUploadBff.Shared` 各自引用 `mistake.proto` + `student.proto` 生成 gRPC Client，会导致同时引用两个共享库的 Portal（如 assistant_portal）出现 `StudentLearningGrpcService` / `MistakeGrpcService` 类型在两个程序集中重复定义（CS0433）。

抽出一个独立的 `Ruoyu.Study.MistakeBff.GrpcClients` 项目集中生成 Client，两个共享库都引用它，避免类型冲突。

## 依赖的 proto

- `mistake.proto`（GrpcServices="Client"）
- `mistake.common.proto`
- `student.proto`（GrpcServices="Client"）

## 生成的 gRPC Client 类

- `MistakeGrpcService.MistakeGrpcServiceClient`
- `StudentLearningGrpcService.StudentLearningGrpcServiceClient`

这些 Client 类由 proto 编译生成，无 C# 源代码。UT 不需要单独覆盖（由 proto 生成，非业务逻辑）。
