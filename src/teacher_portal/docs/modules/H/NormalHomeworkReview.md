# 一次性作业查询与批阅

- 教师作业本统一调用 `GET /api/homework`；BFF 从 JWT 注入 teacherId，Homework 返回 Normal 单项及 PeriodicCheckIn 批次摘要。
- 点击 PeriodicCheckIn 打开进度面板；点击 Normal 打开详情/批阅抽屉。
- Normal 详情中的作业缩略图可点击打开原图预览，支持缩放、拖拽和多图切换。
- `GET /api/homework/{id}` 和 `POST /api/homework/{id}/review` 都由 BFF 注入并校验当前教师身份，客户端 teacherId/reviewerId 不具备授权效力。
- 仅作业所属教师可批阅，且状态必须为 `Submitted`；分数范围 0–100。
- 每张原图提供“在线批改”。工具包含选择、画笔、打勾、文字和拖动；图片支持按钮或滚轮缩放，拖动模式与批注模式明确分离。
- 编辑器加载原图期间先显示缩略图和加载遮罩，原图完整解码后再切换到可批注画布。
- 工具栏保留撤销、删除所选标记和保存操作，不展示重做及版本历史面板。每次保存仍生成新的非破坏性 Revision，后端历史版本和学生原图始终保留。
- 批改保存与“完成批阅”是两个独立动作；`Submitted` 和 `Reviewed` 都允许继续保存图片批注。教师列表默认显示当前批改渲染图，并保留查看学生原图入口。
- 前端使用归一化坐标保存 mark；每个 mark 带稳定 `id`、创建时间 `createdAt` 和本次编辑会话的 `batchId`。批次按一次编辑器会话划分，不依据客户端时钟重新推算。
