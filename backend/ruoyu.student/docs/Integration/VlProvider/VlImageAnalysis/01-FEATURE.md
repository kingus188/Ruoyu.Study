# VlImageAnalysis

## 功能名称和一句话概括

VlImageAnalysis — `ruoyu.student` 调用 VL Provider 对学生上传的图片进行智能分组分析，识别学科、年级和错题边界。

## 所属功能块

- 功能块：`Integration / VlProvider`
- 方向：`student -> VL Provider`

## 核心用户故事

1. **自动分析上传图片**：作为上传分析链路，当学生上传图片后，我希望自动调用 VL 模型对图片进行分组，识别每组的学科、年级和描述。
2. **VL 不可用时降级处理**：作为系统运维人员，我希望 VL Provider 不可用时，上传记录能标记为待人工处理，而不是阻塞整个链路。

## 关键验收条件摘要

- AC-1：student 通过 `IUploadAnalyzer` 接口调用 VL Provider
- AC-2：VL 分析将图片按错题分组（建议不超过 9 张，为 VL 分析能力边界），返回每组的 imageIndices、subject、grade、description
- AC-3：VL 未配置时，上传记录在上传阶段直接标记为 UnderReview；PlaceholderUploadAnalyzer 仅用于管理端手动分析场景
- AC-4：VL 分析失败时记录标记为 Failed，不影响其他记录处理
- AC-5：请求支持重试，4xx 错误（非 429）不重试

## 范围外

- 不实现 VL 模型本身
- 不实现模型训练和优化
- 不实现图片 OCR 识别
- 不实现跨服务统一事务
- 压缩策略、prompt 构造、HTTP 请求体细节、响应解析等实现级细节见 [VlAnalyzer 内部文档](../../VlImageAnalysis/VlAnalyzer/01-FEATURE.md)

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
