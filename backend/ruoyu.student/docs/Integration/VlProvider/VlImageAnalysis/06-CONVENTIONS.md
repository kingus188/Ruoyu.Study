# VlImageAnalysis — 约定

## 命名约定

- 功能块名：`VlProvider`
- 功能点名：`VlImageAnalysis`
- 方向始终标注为 `student -> VL Provider`

## 交互约定

- 只通过 IUploadAnalyzer 接口调用
- VL Provider 是外部服务，不可控
- 分析失败应可回退到人工处理
- 图片压缩在 student 侧完成

## 日志约定

- 记录 studentId、图片数量、分析结果摘要
- 不记录图片二进制内容和完整 base64
- 不记录 API Key
- 记录重试次数和最终结果
