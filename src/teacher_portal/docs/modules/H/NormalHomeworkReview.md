# 一次性作业查询与批阅

- 教师作业本统一调用 `GET /api/homework`；BFF 从 JWT 注入 teacherId，Homework 返回 Normal 单项及 PeriodicCheckIn 批次摘要。
- 点击 PeriodicCheckIn 打开进度面板；点击 Normal 打开详情/批阅抽屉。
- Normal 详情中的作业缩略图可点击打开原图预览，支持缩放、拖拽和多图切换。
- `GET /api/homework/{id}` 和 `POST /api/homework/{id}/review` 都由 BFF 注入并校验当前教师身份，客户端 teacherId/reviewerId 不具备授权效力。
- 仅作业所属教师可批阅，且状态必须为 `Submitted`；分数范围 0–100。
