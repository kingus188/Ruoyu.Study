# VlProvider

本功能块描述 `ruoyu.student` 与 VL Provider（视觉语言模型）之间的交互点。

当前功能点：

- [VlImageAnalysis](./VlImageAnalysis/01-FEATURE.md)

边界说明：

- `student -> VL Provider`：通过 HTTP API 调用 VL 模型对学生上传图片进行分组分析
- VL Provider 是外部 AI 服务，分析失败应可回退到人工处理
