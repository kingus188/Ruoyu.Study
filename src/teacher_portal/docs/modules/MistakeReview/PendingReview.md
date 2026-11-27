# 教师待审核列表

In Mistakes, choose 全部学生 in the header student switcher to review questions across the authorized scope. Selecting an individual student shows that student’s uploads, pending work and archive. Extraction questions require both a linked student and an assigned subject. Legacy reviews retain their existing subject authority. The [shared BFF](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) owns the API and failure mapping.

## 查询与权限

| 方法 | 路径 | 数据 |
|---|---|---|
| GET | `/api/mistake/pending-reviews` | 待审核上传记录摘要，含 sourceUploadId、subject、pendingCount |
| GET | `/api/mistake/pending-items` | 待审核条目、学生、学科/年级、图片与 rootCause 摘要 |

查询参数为 `page`、`pageSize`、可选逗号分隔的 `subjects`。上传摘要默认每页 10、最大 50；条目默认每页 20、最大 100。未传学科表示教师全部授权学科；显式筛选与授权取交集，无授权或交集为空时返回空结果。单学科教师不显示筛选条，自动使用该学科。

条目返回 `id`、`studentId`、`subject`/`subjectName`、`grade`/`gradeName`、`sourceUploadId`、`thumbnailUrl`、`imageUrl`、`imageCount`、`description` 与 `createdAt`；`description` 来自错题根因。图片链接通过既有 `/api/image` 代理，浏览器不直接访问内部 Mistake 服务。

## 分页与混合学科

BFF 经 Mistake HTTP 客户端按每页 50 条读取上传摘要，以 `PendingCount` 求和计算条目总数；跳过整组位于目标页之前的上传，仅查询当前页需要的上传条目，收集足够条目后停止。上传和条目分别按 ID 去重。

同一上传可含多学科条目，因此取回上传条目后再次同时校验 `PendingReview` 状态与有效学科。上传有数学两题、英语一题时，筛数学只能返回两条数学，筛英语只能返回一条英语，“全部”返回三条。不能仅依赖上传摘要的学科过滤。分页总数依赖摘要计数，摘要与去重后实际条目有差异时元数据可能存在偏差；它不是不可变快照。

下游 `MistakeFailureException` 按共享合同映射状态与安全文案；其他异常返回 502 并记录通用日志，请求取消继续传播。当前实现不承诺单个上传读取失败后仍返回部分成功列表。

## Pending questions in the mistake book

The teacher pending-items endpoint accepts an optional `studentId` in addition to the existing paging and subject parameters. The student filter applies before pagination. The list total follows both filters, and `allSubjectsTotal` remains the global badge count. Rows include `questionId` for versioned extraction review. An extraction opens the shared question workspace. Historical items open the [teacher review detail](./ReviewDetail.md).

## Verification

Build both portals and run `node tests/frontend/mistake-book.browser.cjs` with Playwright. The browser fixture exercises desktop and phone layouts, student filtering and confirmation for both roles. The shared BFF and portal tests cover authorization, pagination and upstream failures.
