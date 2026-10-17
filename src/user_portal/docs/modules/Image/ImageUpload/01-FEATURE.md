# 图片上传 (ImageUpload)

## 核心用户故事

作为学生用户，我希望上传错题图片，以便系统帮我分析和归类错题。

## 功能名称和一句话概括

图片上传 — 两阶段上传错题图片（暂存 + 提交）并支持图片查重。

## 补充约束

- 两阶段上传：先通过 gRPC StageImage 暂存到 Student Service，再提交到 Student Service
- 单张图片最大 15MB，请求体最大 20MB
- partId 仅允许字母数字字符
- 上传失败时清理已暂存的 staging 文件（通过 gRPC）
- 支持重复图片检测（返回 duplicates 列表）

## 关键验收条件摘要

1. [ ] 上传图片片段通过 gRPC StageImage 暂存，返回 partId
2. [ ] 提交图片上传（含 partIds），Student Service 创建上传记录
3. [ ] 提交时检测重复图片，返回 duplicates 信息
4. [ ] 缺少 partIds 时返回 400；缺少 studentId 或学生不属于当前账户时返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)）
5. [ ] 无效 partId（含非字母数字字符）时返回 400
6. [ ] gRPC 调用失败时返回 502 并清理 staging 文件

## 明确列出"范围外"

- 不处理图片内容的实际分析（由 Student Service 的 VL 模型处理）
- 不处理图片格式校验（仅检查文件非空和大小限制）
- 不处理上传进度通知

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
