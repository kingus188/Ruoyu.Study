# 一次性作业提交

公开 BFF 请求体使用 `studentId`、单次最多 9 个 `partIds` 和可选 `comments`。选择图片时浏览器只生成本地预览；点击提交后才逐张调用 `/api/image/upload-part`，并在全部暂存成功后提交 `partIds`。浏览器不得声明正式 `imagePaths`。

BFF 先验证账号与 Student 关联并预检作业归属，再调用 Student 将暂存图片转正。Homework 提交失败时，BFF 对本次转正图片执行补偿删除。

Normal 在 `Pending`、`Submitted` 和 `Reviewed` 状态都允许上传图片。首次提交把 `Pending` 更新为 `Submitted`；后续上传将新图片追加到已有图片，保持当前状态及已有批阅结果。单次最多上传 9 张，单个作业累计最多 30 张；未提供新备注时保留原提交备注。详情分别展示 `assignmentInstructions`、`submissionComments`、`score`、`reviewComments`。
