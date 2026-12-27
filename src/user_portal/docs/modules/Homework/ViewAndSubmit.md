# 学生作业查看与提交

## Vocabulary moved to daily learning

Current authority: [ADR-0024](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md).

Homework list APIs exclude VocabularyPlan before counts and pagination, including legacy rows. Only Normal and PeriodicCheckIn appear in the student homework list. Vocabulary is reached and configured from the daily page. This supersedes the VocabularyPlan card description below; historical references stay stored.

学生端“作业”由 `App → RecordList → HomeworkList → HomeworkCard` 展示当前选中学生的作业。The page uses the shared page heading. Each status group is one surface of list rows. A row shows the subject mark, the title with one meta line and the next step on the right: **去提交** for pending work (a passed deadline is marked red on the meta line, not on the button), the score for reviewed work, otherwise a detail arrow. On phones a check-in row puts its seven days on a second line.

## 时间与状态筛选

- 默认按布置时间查询最近 2 周，包含今天共 14 个本地自然日。
- 一个起止日期控件，保留“最近 2 周”和“最近一月”快捷按钮；最近一月表示最近 30 个自然日。
- 手动提交完整、有效的日期变更或点击快捷按钮后立即更新列表，没有独立查询按钮。
- 单次最多查询 90 个自然日，不提供“全部时间”；可移动日期范围查看更早的作业。
- 日期缺失、无效、倒置、结束日期晚于今天或跨度超过 90 天时就地提示，保留之前有效的结果，不发送无界查询。
- 不提供学科过滤、不加载学科筛选选项，也不继承错题页选中的学科；卡片仍显示其学科标签。
- 状态筛选为全部、待提交、已提交、已批阅。按钮数量来自整个日期范围内当前学生的状态计数，不是当前页的卡片数量；分组标题数量表示本页该组卡片数。When the status counts show that a group has more cards on other pages, its header reads “本页 N · 共 M”, where M is that status count.不重复显示日期范围或总数汇总行。
- The date range is one line above the status filter; its two shortcuts form one segmented control. The type switch (全部作业 / 普通作业 / 错题重练) ends the same line, and takes its own line on a phone. On a tablet or phone the two date fields fold behind a button that shows the current range. The status filter is a row of underline tabs directly above the list. A zero count is muted and an unknown count shows a dash. Empty status groups are not drawn.
- 切换时间或状态回到第一页；翻页和提交后的刷新保留有效筛选。切换学生重置为最近 2 周和全部状态，关闭原学生详情；退出、切学生、重查和卸载取消旧请求并拒绝迟到结果。

## 作业导航角标

“作业”一级导航的数字红标提示需要提交的作业：数量是当前查询窗口内的待提交计数（`statusCounts[1]`），与页内“待提交”筛选按钮同源同义，含尚未首次打卡的周期任务（打卡任务首次提交前状态为待提交）。

角标与列表往返合并，不产生重复查询：挂载的作业页在每次列表响应后发布 `statusCounts[1]`（`useHomeworkBadge` 单例），提交、翻页或筛选刷新后免费更新；旧服务响应缺少 `statusCounts` 时保持原值。登录或切换学生发生在其他一级页时，`GET /api/homework?studentId=&status=1&page=1&size=1`（默认最近两周窗口边界）补一次计数查询并读 `pageMeta.totalCount`；在作业页上发生时由列表重载发布，不再补查。退出登录立即归零；读取失败或为 0 时隐藏角标。

## 清单接口

`GET /api/homework` 的参数和服务端过滤规则以 Homework 的[作业清单查询](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/ListQuery.md)为准。前端发送 `studentId`、`createdFrom`、`createdBefore`、`page`、`size`，选中特定状态时增加 `status`，不发送 `subject`。

Date boundaries use local midnight and the midnight after the inclusive end,
retaining each UTC offset across daylight saving changes. Filter by student and
`assignedAt ?? createdAt`, then status; pages contain 20 items ordered by assignment
time and ID descending. Normal and check-in tasks follow the same range. Teacher
edits refresh assignment time; submissions/reviews do not. Old rows and service
responses fall back to `createdAt`. A check-in row names its window and the daily photo (“每天传一张照片”) in its meta line.

响应为 `success/data` 信封，`data` 含 `items`、`pageMeta` 与 `statusCounts`。新前端兼容旧服务暂未返回 `statusCounts` 的情况：隐藏状态数量，不用当前页数量冒充总计。先部署 Homework 后端，再部署学生前端。

## 授权与错误

前端的学生 ID 是当前选择，不是身份权威。User Portal 从 JWT 取得 Account ID，通过 Student 验证所选学生与账户关联，向 Homework 只转发唯一的已验证 `studentId`，保留编码后的日期、状态和分页条件，不转发用户 JWT。未关联学生返回 403 `HOMEWORK_FORBIDDEN`；依据 [ADR-0002](../../../../../docs/adr/0002-homework-identity-authority.md)。

列表失败就地显示重试；日期校验错误不清空已有有效结果。作业详情的 403/404 和提交错误沿用对应能力文档。图片上传经 BFF、Student 暂存及 Homework 提交转正，不接受把不可信路径直接当作最终图片引用。

## 卡片与详情

- Normal detail shows the title, subject, status, assignment time, deadline, instructions and current grading scheme (正确率, 分数制 or 不计分). After review it shows the result. See [Normal submissions](./NormalHomeworkSubmission.md) for uploads and additional images.
- A Normal row names its status once, at the start of its meta line. The deadline appears only while the work is pending and is highlighted within 36 hours. The grading scheme appears until a score replaces it. When the meta line wraps, the last fact goes down together with the assignment date, so the date never stands alone on a line.
- The Normal detail puts the teacher review above the assignment requirements once reviewed. Pending work shows how many days remain before the deadline, and unreviewed work past its deadline shows “已过截止”. Submitted pictures are numbered, and annotated ones are marked “批注”. Appending more pictures is a secondary action that shows the uploaded count out of 30.
- PeriodicCheckIn：卡片后台读取日历展示周期、今日状态和完成天数；详情展示 `submitted/absent` 日历。只允许当天提交，已打卡照片可预览，不伪造迟到或评分状态。见[每日打卡提交](./DailyCheckInSubmission.md)。 The detail's calendar comes before the requirements. Past `absent` days read as missed (“漏打”) and later ones as not started, and its summary counts only past days as missed. The layout is described in the [frontend spec](../../../frontend/docs/frontend-spec.md).
- VocabularyPlan：当前页按 `planId` 一次批量读取进度，点击进入每日学习，不走普通提交或打卡日历。状态、缺失计划与统计口径见[统计与作业进度](../Vocabulary/Statistics.md)。

清单不携带完整提交图片、分数或日历。`useHomeworkList` 为当前页的周期任务读取日历，为已提交/已批阅的普通作业读取详情；单个后台读取失败不阻断其他卡片。教师姓名不由学生清单契约提供，不构造姓名展示。

## 验证

- 学生前端执行 `npm ci && npm run build`。
- 仓库根执行 `node --test tests/frontend/homework-cards.test.cjs tests/frontend/student-mistakes-landing.test.cjs`，覆盖真实 composable、日期/DST、无学科请求、分页、计数、刷新、失败与过期请求隔离。
- 仓库根执行 `node --test tests/frontend/checkin-calendar.test.cjs`. It runs the shared check-in calendar and the student `CalendarGrid`, and covers the summary, missed and upcoming days, days missing from the read, joined runs, clicks for students and teachers, the load-failure alert and late answers.
- 仓库根执行 `node --test tests/frontend/student-homework-annotations.test.cjs`，覆盖详情缩略图与全屏预览叠加教师批注、无批注图片与打卡照片保持原图，以及叠加层随缩放提高分辨率且不超过画布上限。 The same file also covers the detail layout: the review comes first, pictures are numbered and annotated ones badged, the deadline counts down or shows overdue, and appending is a secondary action.
- User Portal 执行 `dotnet build UserPortal.sln --configuration Release` 与适用的 `dotnet test`；`HomeworkAuthorizationTests` 校验学生授权及日期 offset 透传。
- Homework 端点、真实仓储和 PostgreSQL 验证入口见服务端清单文档。受控浏览器可用 [homework-fixture.cjs](../../../../../tests/frontend/homework-fixture.cjs) 服务学生真实构建与虚构作业，核对日期自动生效、两个快捷按钮、状态、分页、手机布局和学生切换；不访问真实服务。

## Teacher assignment attachments

An [assigned report exercise](../../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md#assigning-an-exercise) opens through 下载练习 PDF with the current learner session. Submit answers using the normal photo flow.

Normal and check-in details display `attachments` independently of student
submission images. The shared `HomeworkAttachments` component provides thumbnail
grids under “附件”, a separate “相关链接” group, full-image preview and HTTP(S) links opening in a new tab with
`noopener noreferrer`. Missing/null collections in old data render no section.
Teacher attachments are read-only for students and do not count toward submission
image limits. Submitted tasks cannot be deleted by their teacher; updated
instructions and attachments are visible on the next detail load. The contract
is owned by [Homework](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/Homework.md#assignment-attachments-editing-and-deletion).

Presentation details, compact grading badges and fixed detail actions are defined
in the [frontend spec](../../../frontend/docs/frontend-spec.md#homework-assignment-attachments).
