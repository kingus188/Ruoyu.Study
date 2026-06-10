# 枚举选项查询 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| 枚举项 record | EnumOption(Value, Name, DisplayName) | EnumOption(1, "CHINESE", "语文") |
| 响应 record | EnumOptionsResponse(6 个 List) | EnumOptionsResponse(UploadStatuses, ...) |
| API 路由 | api/enum-options | GET /api/enum-options |

## 日志和安全要求

本功能无日志输出（纯静态数据返回）。

## 错误消息格式约定

本功能无错误场景（纯静态数据，始终返回 200）。
