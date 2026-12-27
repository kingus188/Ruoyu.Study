# 一次性作业提交

公开 BFF 请求体使用 `studentId`、单次最多 9 个 `partIds` 和可选 `comments`。选择图片时浏览器只生成本地预览；点击提交后才逐张调用 `/api/image/upload-part`，并在全部暂存成功后提交 `partIds`。浏览器不得声明正式 `imagePaths`。

BFF 先验证账号与 Student 关联并预检作业归属，再调用 Student 将暂存图片转正。Homework 提交失败时，BFF 对本次转正图片执行补偿删除。

Normal 在 `Pending`、`Submitted` 和 `Reviewed` 状态都允许上传图片。首次提交把 `Pending` 更新为 `Submitted`；后续上传将新图片追加到已有图片，保持当前状态及已有批阅结果。单次最多上传 9 张，单个作业累计最多 30 张；未提供新备注时保留原提交备注。详情分别展示 `assignmentInstructions`、`submissionComments`、`score`、`reviewComments`。

Submitting expands a panel inside the homework detail drawer; no second drawer
opens. Chosen pictures are uploaded one by one after the footer's “提交作业” is
pressed, and each picture shows its state. If some fail, nothing is submitted. The student can tap a
failed picture to re-send only that one, or remove it, and then submit. Pictures
already sent are not sent again. While pictures failed, the footer button reads
“重试并提交” and does the re-sending itself.

Before submitting, the student can open any chosen picture at full size, replace it
there without losing its place, remove it, or change the order. `partIds` follow the
order on screen. On desktop, pictures can also be dropped anywhere on the page or
pasted, under the same 9 and 30 limits. Files that are not pictures are skipped with a
message. After success a receipt at the top of the detail names what was sent.

Verification, from the repository root: `node --test tests/frontend/student-homework-submit.test.cjs`,
and `node tests/frontend/student-homework-submit.browser.cjs` after the student build
(Chromium and WebKit through the external Playwright runtime).

In “我的提交”, submitted and reviewed homework shows the latest successful
submission date and time (`detail.submittedAt`) in the student's device time
zone, to the minute. Appending a submission refreshes this time. Pending work
and older records without a valid timestamp omit the time row.

## Assigned worksheet

A normal assignment with a question-bank worksheet displays a PDF download in its attachments. The download runs through the authenticated portal for the selected learner and returns the A4 PDF reviewed by the teacher. The learner can print it and submit work through the usual assignment action.

## 教师批注

Thumbnails fit the entire submission above the caption. The preview scales text and stroke widths with the picture, including on small screens. 本页批注 opens a readable list of text marks for that picture in document order. It is absent on pages without text. Closing the list leaves the preview open.

教师在任一原图上保存过批注后，学生打开作业详情看到的就是“原图 + 教师当前批注”：缩略图和全屏预览都在原图上叠加 `detail.annotations` 中该图的当前 Annotation Document，预览缩放、拖动时批注随图片同步变换并保持清晰。批注随教师保存实时生效，与作业是否已“完成批阅”无关；没有批注的图片（包括批阅后追加上传的图片）显示原图，周期打卡照片不叠加批注。

按 [ADR-0007](../../../../../docs/adr/0007-homework-annotation-current-document.md)，学生原图与 JSON 是权威数据，学生端不下载合成图片；`/api/image` 重定向到跨域对象存储，前端也不在浏览器内合成新图片，而是与教师端共用 `@shared/utils/homeworkAnnotation` 的 Canvas 绘制规则叠加显示。Homework 详情接口与 User Portal BFF 已原样返回 `annotations`，无需后端变更。
