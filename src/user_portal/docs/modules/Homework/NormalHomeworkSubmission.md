# 一次性作业提交

公开 BFF 请求体使用 `studentId`、最多 9 个 `partIds` 和可选 `comments`。`partIds` 来自 `/api/image/upload-part`；浏览器不得声明正式 `imagePaths`。

BFF 先验证账号与 Student 关联并预检作业归属，再调用 Student 将暂存图片转正。Homework 提交失败时，BFF 对本次转正图片执行补偿删除。

Normal 仅 `Pending` 状态显示提交入口；`Submitted` 等待教师批阅，`Reviewed` 展示分数和评语。详情分别展示 `assignmentInstructions`、`submissionComments`、`score`、`reviewComments`。
