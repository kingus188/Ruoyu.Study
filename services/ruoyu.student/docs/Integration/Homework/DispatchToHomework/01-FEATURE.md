# DispatchToHomework

## 功能名称和一句话概括

DispatchToHomework — `ruoyu.student` 在上传分析完成后，将图片分组结果分发到 `ruoyu.homework` 创建作业条目。

## 所属功能块

- 功能块：`Integration / Homework`
- 方向：`student -> homework`

## 核心用户故事

1. **分析完成自动建作业**：作为上传分析链路，当一组图片被判定为作业内容时，我希望自动调用 Homework 服务创建作业条目。
2. **分发失败不影响错题提交**：作为系统运维人员，我希望作业分发失败时不影响错题提交链路。

## 关键验收条件摘要

- AC-1：student 通过 gRPC 调用 homework 的 `CreateHomework`
- AC-2：请求必须携带 `studentId`、`subject`、`grade`、`imagePaths`、`comments`
- AC-3：调用失败时记录错误日志，返回 false，不抛异常
- AC-4：作业服务不可用时，健康检查返回 false，跳过分发

## 范围外

- 不实现 Homework 服务端创建作业的业务逻辑
- 不实现作业提交、审核、删除、查询
- 不实现 portal 页面交互
- 不实现跨服务统一事务

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
