# Mistake Service 集成 (MistakeService)

## 核心用户故事

> 作为 Teacher Portal，我需要与 Mistake Service 交互以查询和审核错题条目。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| IMistakeHttpClient.GetPendingReviewUploadsAsync | 出 | HTTP | 获取待审核上传记录列表 |
| IMistakeHttpClient.GetMistakeItemsByUploadAsync | 出 | HTTP | 获取上传记录下的错题条目 |
| IMistakeHttpClient.GetMistakeItemAsync | 出 | HTTP | 获取单条错题详情 |
| IMistakeHttpClient.GetMistakeItemListAsync | 出 | HTTP | 获取学生错题列表 |
| IMistakeHttpClient.ReviewMistakeItemAsync | 出 | HTTP | 审核错题条目（确认/退回） |
| IMistakeHttpClient.DeleteMistakeItemAsync | 出 | HTTP | 删除错题条目 |
| IMistakeHttpClient.AddMistakeItemAsync | 出 | HTTP | 添加错题条目 |
| IMistakeHttpClient.CompleteUploadReviewAsync | 出 | HTTP | 完成上传记录的审核 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 查询类调用失败 | 返回 502 Bad Gateway |
| 单条审核失败 | 返回 502 Bad Gateway |

## 配置

| 配置项 | 说明 |
|--------|------|
| MistakeService:BaseUrl | HTTP 地址（默认 localhost:5007） |

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
