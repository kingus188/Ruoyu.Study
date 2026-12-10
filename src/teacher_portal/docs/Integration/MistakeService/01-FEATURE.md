# Mistake Service 集成 (MistakeService)

> 错题服务由外部仓库 [Emenda](https://github.com/philfanzhou/Emenda) 提供（原仓内 Mistake 服务已按 ADR-0031 退役；standalone 产品模式，18 个业务端点 wire 合同不变）。本 Portal 经共享 `MistakeBff.HttpClients` 调用，凭据为 `MistakeService:ApiKey`。

## 核心用户故事

> 作为 Teacher Portal，我需要与错题服务（Emenda）交互以查询错题条目。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| IMistakeHttpClient.GetPendingReviewUploadsAsync | 出 | HTTP | 获取待审核上传记录列表 |
| IMistakeHttpClient.GetMistakeItemAsync | 出 | HTTP | 获取单条错题详情 |
| IMistakeHttpClient.GetMistakeItemListAsync | 出 | HTTP | 获取学生错题列表 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 查询类调用失败 | 返回 502 Bad Gateway |

## 配置

| 配置项 | 说明 |
|--------|------|
| MistakeService:Url | HTTP 地址（默认 localhost:5007，指向 Emenda 容器） |
| MistakeService:ApiKey | Emenda per-caller 凭据；非空时每个请求附加 `X-Emenda-Api-Key`（ADR-0031） |

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
