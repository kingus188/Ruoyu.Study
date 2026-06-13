# OssImageStorage — 约定

## 命名约定

- 功能块名：`Oss`
- 功能点名：`OssImageStorage`
- 方向始终标注为 `student -> OSS`

## 交互约定

- 只通过 IOssService 接口交互
- OSS 不是业务真相源，引用关系才是
- `DeleteOssObject` 当前未做 bucket 级保护
- `MoveOssObject` 不允许目标 bucket 为 Uploads
- 开发环境使用 LocalFileOssService

## 日志约定

- 记录操作类型、对象路径、操作结果
- 不记录图片二进制内容
- OSS 操作耗时超过阈值时记录 warning
