# 外部系统交互索引

本服务与以下外部系统交互，每个系统有独立的集成文档：

| 外部系统 | 协议 | 集成点数 | 详细文档 |
|----------|------|----------|----------|
| Identity Service | gRPC + HTTP | 4 | [IdentityService/01-FEATURE.md](./IdentityService/01-FEATURE.md) |
| Student Service | gRPC | 5 | [StudentService/01-FEATURE.md](./StudentService/01-FEATURE.md) |
| Mistake Service | gRPC | 8 | [MistakeService/01-FEATURE.md](./MistakeService/01-FEATURE.md) |
| OSS (S3 兼容) | HTTP | 3 | [OssStorage/01-FEATURE.md](./OssStorage/01-FEATURE.md) |

## 集成总表

完整的接口级集成矩阵见 [Integration.md](../overview/Integration.md)。

## 失败语义总览

各外部系统的失败降级策略见对应集成文档。总体原则：
- 查询类失败：返回 502 或降级返回空数据
- 写入类失败（审核后清理）：仅记录日志，不阻塞主流程
- 登录时下游失败：降级处理，不阻塞登录
