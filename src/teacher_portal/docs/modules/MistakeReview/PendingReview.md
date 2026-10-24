# 教师待审核列表

教师“审核”页显示全部学生在当前教师授权学科内的待审核错题，逐条打开 `ReviewDetail` 弹窗确认或退回，不提供批量审核。端点实现、DTO 与公共失败映射由 [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)主责；教师侧通过 `ISubjectResolver` 从教职学科配置取得权限。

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

## 页面行为

- 顶部汇总条显示全部授权学科的“N 道待审核”，不随当前学生或单学科筛选变成局部数。
- 多学科教师显示“全部”和各授权学科，数量由对应 `pending-items?page=1&pageSize=1` 的 `total` 并行读取；失败隐藏数量，不编造零值或阻塞条目列表。
- `ReviewQueueCard` 先显示学生头像与姓名，再显示学科、年级、时间、AI 根因与“审核”入口；去掉重复“待审核”标签与“共 N 条记录”行。姓名优先用条目值，其次从已加载学生反查。
- 点击卡片打开详情弹窗，点击缩略图打开图片；审核后刷新列表、汇总与导航待审核总数。列表与计数请求随切学生、退出、换页、刷新或卸载失效，迟到结果不能恢复旧数据。
- 卡片沿用根因重分析状态：Pending/Running 显示“AI 分析中”，Failed 显示失败，Done 清除状态并更新文本。重新分析不改变审核状态。

完整布局与共享弹窗宽度见[教师前端规格](../../../frontend/docs/frontend-spec.md)，详情交互见[审核详情](./ReviewDetail.md)。

## 根因重分析刷新

`useReanalyzePolling` 为列表和两个详情组件共享的模块单例。列表挂载时用 `loadActiveOnMount()` 恢复活跃任务并继续轮询；列表级 `onJobDone` 按 itemId 就地更新 `description` 与 `rootCause`，同步当前选中项和已读详情，不重排列表。

任务失败保留原根因并提示错误；并行任务分别更新各自条目。详情打开时由详情显示完成提示，列表仍更新但跳过重复 toast；详情关闭时列表负责提示。卡片通过 `getStatusForItem` 独立显示对应任务状态。

## 验证

共享后端及教师控制器测试覆盖无学科、交集过滤、混合上传、状态过滤、分页与下游失败；真实实现位于共享库，而非历史 `backend/Controllers/MistakeController.cs`。前端专项执行实际 Vue 组件与响应式状态：

```bash
node --test tests/frontend/teacher-list-pages.test.cjs tests/frontend/portal-pending-record-card.test.cjs
```

教师前端目录执行 `npm run build`。核对汇总/筛选数量、学生优先卡片、详情关闭后任务完成、多个任务、失败保留根因和刷新恢复；前端替身不代表真实服务或部署环境已验收。通用验证命令见[前端测试入口](../../../../../tests/frontend/README.md)。
