# Mistake Service 集成 (MistakeService)

## 核心用户故事

> 作为 Teacher Portal，我需要与 Mistake Service 交互以查询和审核错题条目。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| MistakeGrpcService.GetPendingReviewUploads | 出 | gRPC | 获取待审核上传记录列表 |
| MistakeGrpcService.GetMistakeItemsByUpload | 出 | gRPC | 获取上传记录下的错题条目 |
| MistakeGrpcService.GetMistakeItem | 出 | gRPC | 获取单条错题详情 |
| MistakeGrpcService.GetMistakeItemList | 出 | gRPC | 获取学生错题列表 |
| MistakeGrpcService.ReviewMistakeItem | 出 | gRPC | 审核错题条目（确认/驳回） |
| MistakeGrpcService.DeleteMistakeItem | 出 | gRPC | 删除错题条目 |
| MistakeGrpcService.AddMistakeItem | 出 | gRPC | 添加错题条目 |
| MistakeGrpcService.CompleteUploadReview | 出 | gRPC | 完成上传记录的审核 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 查询类调用失败 | 返回 502 Bad Gateway |
| 单条审核失败 | 记录为失败 ID，继续处理其余条目 |
| 批量审核部分失败 | 返回 processedCount 和 failedIds |

## 配置

| 配置项 | 说明 |
|--------|------|
| MistakeService:GrpcUrl | gRPC 地址（默认 localhost:5006） |

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
