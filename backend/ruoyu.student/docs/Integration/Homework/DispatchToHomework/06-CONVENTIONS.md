# DispatchToHomework — 约定

## 命名约定

- 功能块名使用外部系统域名：`Homework`
- 功能点名使用交互动作：`DispatchToHomework`
- 文档名固定为 `01` 到 `06`

## 交互约定

- 只写 student 侧需要负责的字段
- 不把 homework 内部表结构写成 student 的实现细节
- 分发失败不抛异常，返回 false

## 日志约定

- 记录 `studentId`、`subject`、图片数量
- 不记录图片二进制内容
- 成功时记录 `homework_id`
