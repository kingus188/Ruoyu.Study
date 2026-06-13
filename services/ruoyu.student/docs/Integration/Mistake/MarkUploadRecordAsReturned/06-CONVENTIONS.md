# MarkUploadRecordAsReturned — 约定

## 命名约定

- 功能块名使用外部系统域名：`Mistake`
- 功能点名使用交互动作：`MarkUploadRecordAsReturned`
- 文档名固定为 `01` 到 `06`

## 交互约定

- 只写 student 侧需要负责的字段
- studentId 必须参与归属校验
- 不把 mistake 内部表结构写成 student 的实现细节

## 日志约定

- 记录 `recordId`、`studentId`
- 不记录图片二进制内容
