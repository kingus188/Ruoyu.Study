# VlImageAnalysis — 约定

## 命名约定

- 功能块名：`VlProvider`
- 功能点名：`VlImageAnalysis`
- 方向始终标注为 `student -> VL Provider`

## 职责分层约定

- `Integration/VlProvider/VlImageAnalysis/`：只写外部边界（调用方向、协议契约、输入输出、降级策略、失败语义、安全/配置边界）
- `docs/modules/VlImageAnalysis/VlAnalyzer/`：写实现级细节（压缩策略、prompt 构造、HTTP 请求体、响应解析、重试细节、Placeholder 实现）
- 两层之间通过链接引用，不双写

## 交互约定

- 只通过 IUploadAnalyzer 接口调用
- VL Provider 是外部服务，不可控
- 分析失败应可回退到人工处理

## 日志约定

- 记录 studentId、图片数量、分析结果摘要
- 不记录图片二进制内容和完整 base64
- 不记录 API Key
