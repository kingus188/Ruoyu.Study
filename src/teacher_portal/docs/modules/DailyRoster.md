# 教师日常：全班看板

The teacher portal shows the 日常 tab only after sign-in or session verification confirms an English subject assignment.

教师进入一级页“日常”先看全部管辖学生，而不是先选一个学生。该页顶栏不显示学生切换（`PortalShell` 的 `hideStudentSwitch`），其他一级页仍按当前学生工作。日期统一由服务端按北京时间计算（[ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md)），浏览器时钟不决定“今天”。

统计口径分别引用 Student [CheckIns](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/CheckIns.md)、[Overview](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Overview.md)、[ErrorProne](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/ErrorProne.md)、[PlanStats](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/PlanStats.md) 与[听课日历](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md)。Portal 不计算领域计数，不写打卡、计划日或学习记录。

## HTTP 与权限

| 路由 | 说明 |
|---|---|
| `GET /api/admin/vocabulary/roster` | 每名管辖学生一行：`studentId`、`available`，可读时另含 `localDate`、`vocabularySize`、`dueReviews`、`plan`（与概览相同的白名单计划）、`checkIns`（最近 7 天加今天）、`errorProne`（只有 `total`）、`progress`（`learnedWords/totalWords/learningProgress`） |
| `GET /api/admin/textbook-audio/roster` | 每名管辖学生一行：`studentId`、`available`，可读时另含 `today`、`trackingFrom`、`days`（最近 7 天加今天的 `date/listenedMs/completed/state`）、`monthCheckIns`（本月截至今天的达标天数）；Student 返回时另含 `goalMs`（打卡目标毫秒数，柱高、“有效收听超过…”与提醒文案都引用它，缺失时仅显示上回退为 10 分钟） |
| `GET /api/admin/vocabulary/students/{studentId}/check-ins?from=&to=` | 单个学生的打卡日历，首尾包含，跨度 1..62 天，供学生详情的月历使用 |

- 名单路由复用教师身份、英语学科 3 的校验，再由 `IStudentInfoFetcher` 取全部管辖学生；没有关联学生时返回空名单且不调用 Student。未登录 401，无教师身份或英语 403，身份依赖异常固定 503；取消继续传播。查询参数（如 `studentId`）不参与授权或出站。打卡路由沿用单学生三步授权，`from`/`to` 必须各出现一次且为 `yyyy-MM-dd`，否则 400。
- 名单在 BFF 内逐人调用已有 Student 只读接口，最多 4 名学生并发：背单词每人读概览，再以概览的 `localDate` 读打卡与易错词总数（易错词只读每页 1 条取 `total`）；概览失败时仍使用 BFF 服务端北京时间读取打卡历史，保留 `localDate`、`checkIns`，其他统计为 null；全部计划的进度合并为每 100 个一次 `plans/stats`，每个计划的归属必须与概览中的学生一致。听课文每人读本月日历，最近 7 天跨月时再读上个月；日期缺漏或重复视为读取失败。
- 单个学生的概览失败时 `available:false`，但独立可读的打卡历史仍展示，并参与“今天已完成／昨天未完成”筛选；听课日历失败时该行只有 `studentId` 与 `available:false`；概览成功但打卡、易错词或进度失败时，对应字段为 `null`。前端把 `null` 显示为“—”，不当作 0。名单整体保持 200，便于看到其他学生；词汇名单另返回 `unavailableCount`，前端明确提示部分统计不可用。
- 出站沿用 `StudentService:Url`、只发送规范学生 ID、日期与分页，不携带浏览器 JWT 或 Identity 凭据；全部响应 `Cache-Control: no-store`，上游未列明字段丢弃。

## 页面

- 背单词 / 听课文为下划线标签，标签旁显示“昨天 完成数/应完成数”，右侧显示服务端日期。只请求当前标签的名单；切换标签会取消旧请求，读取新标签，避免同时查询两份全班数据。
- 汇总区：昨天完成人数大数字与每名学生的完成头像，未完成的学生列在下方并可“只看他们”；近 7 天完成（达标）人数柱图，今天为斜纹；右侧三个数字同时是筛选（背单词：今天已完成、复习积压、未设置；听课文：今天已达标、近 7 天没听，以及静态的人均每天分钟）。
- 名单固定按“需关注优先”排列（提醒权重之和从高到低，相同时按姓名），只提供筛选，不提供排序选择。名单区（不含左侧导航栏）宽度 ≥884px 时为表格，表头只出现一次星期；更窄时为卡片（≥620px 两列）。每行最多显示两条提醒，按重要性：已 N 天未完成（N≥3）/ 昨天未完成、未设置、复习积压（全部到期复习 ≥ 3 × 每组词数）、易错词偏多（≥6）；听课文为近 7 天没听（已开始记录的日子都为 0，且至少一天早于今天）、昨天未达标。没有提醒显示“正常”。提醒只用于排序和查看，不写入数据。
- 管理 opens 学习计划 for the selected student. The drawer contains the scope editor and the notebook together. 点卡片上的近 7 天打卡点在该卡片内、紧接打卡点下方展开打卡月历（宽屏表格中在整行下方；可翻到最早计划所在月，再点收起；切换背单词 / 听课文时收起），抽屉不再提供学习概览。生词本见[教师管理学生生词本](./Vocabulary/TeacherVocabularyNotebook.md)。The drawer opens with the current group size and scope. 每日学习量 and 教材 save separately. Opening 调整范围 leaves management with the student. 接管当前计划 transfers control with the existing count and scope. 撤销指派 returns control to the student. 打开抽屉会把该学生设为当前学生；关闭抽屉后重新读取全班名单。听课文点行打开听课日历与逐遍明细抽屉，可上一位 / 下一位翻看当前筛选结果。
- 名单下方不显示班级共性易错词，也不显示口径说明。
- A student who has not finished today shows **催一下** before 管理 (vocabulary) or before the arrow (listening); it does not open the row. Table breakpoints follow the roster area’s own width, not the window, so the left rail never pushes the action column out of view. From 884 to 1019px (a 1280–1439px screen with the rail) the table uses compact columns; from 1020px it uses roomy ones. In both, 催一下 sits on one line with 管理 (vocabulary) or the arrow (listening). Number columns are right-aligned and wide enough for four digits and a unit. In 词书进度 the figure sits above its bar, so every bar in the column has the same length and rows can be compared. The compact table leaves out the initial avatar so the student's plan line is shown in full; a longer line wraps between its “·” parts instead of ending in an ellipsis, and a part that moves to a new line starts flush, without the “·”. Rules, texts and sending: [Student reminders](./StudentNudge.md).

Selecting a vocabulary statistic moves focus to the matching roster filter. The roster shows the number of matching students and explains how to open their words. The 已掌握, 待复习 and 易错词 buttons open the student's 学习情况 tab with the matching list selected. Closing returns focus to that student's count. 管理 opens 学习计划. See [teacher word lists](./Vocabulary/TeacherVocabularyWords.md) for the contract and layout.

Daily settings and listening details follow the [Teacher dialog action rules](../../frontend/docs/frontend-spec.md#teacher-task-dialog-actions). Scope saves in place and revoke sits below the editor. The listening details keep previous/next student navigation and position in the fixed footer.

### Reviewing listening records

The Daily board uses the service's Beijing date across skins. It omits the device's decorative date in 日知. Positive listening times under one minute appear as `<1 分` in the roster. The weekly chart describes these days as 不足 1 分钟.

On phones the class summary shows yesterday's calendar date next to the result. The seven daily bars share a single headcount scale based on the largest tracked group in the week. An empty bar labelled 0 means no one checked in. A dash means no tracking data was available for that day.

When the batch contains more than one reporting date, the board requests the roster once more. Only rows matching the most recent service date contribute to the counts, filters and reminders. Older rows remain accessible in the full list with a warning and a retry action.

In 听课文, 查看名单 focuses the 昨天未达标 filter and brings the matching students into view. The roster shows the result count. Select a student to open the [listening calendar](./ListeningCalendar.md). 催一下 remains a separate action. If some records are unavailable, the summary covers only readable records and a warning offers a retry. If all records are unavailable, the roster remains accessible and the class summary is hidden.

## 验证入口

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release
```

`Tests/DailyRosterBoundaryTests.cs` 覆盖授权与零下游调用、出站路径与无凭据、白名单、单学生或单字段失败、统计归属不符、跨月读取与打卡日期范围校验。

Teacher frontend 执行 `npm run build`；仓库根运行 `node --test tests/frontend/teacher-daily-roster.test.cjs` 验证提醒、筛选、排列与趋势规则。浏览器验收见[前端测试说明](../../../../tests/frontend/README.md#教师日常全班看板)。受控 fixture 不代替真实部署验收。

## Vocabulary batch reads

`Teacher:Statistics:BatchVocabularyRoster` defaults to false. With the flag enabled, the BFF resolves the English teacher's managed students as usual and posts groups of up to 100 distinct IDs to Student's `/api/vocabulary/roster/summary`. Lexarbor returns one ordered summary per learner. The BFF validates each owner, reporting date, eight-day calendar and plan/progress pairing before projecting the public fields. An empty class still needs only the directory lookup.

An unavailable, incomplete or invalid batch triggers the existing individual reads for that group. An unavailable overview can still have a readable calendar. The BFF logs the number of students in each fallback. Disable the flag to restore individual reads for all classes. See the [API benchmark and test-host baseline](../../../../docs/overview/vocabulary-roster-benchmark.md).

## Shared request budget

Vocabulary statistics and listening calendars share one process-wide request budget across all
teachers. `Teacher:Statistics:MaxConcurrency` defaults to 4 (1–32), `QueueLimit` to 64 (1–1024),
and `QueueTimeoutSeconds` to 2 (1–30). The queue limit counts waiting requests; available permits
are acquired immediately. A full or expired queue returns fixed 503, and cancellation
removes a waiter without consuming a permit. The permit covers the complete response body and
is released on transport/body failures. Each replica has its own budget; database pool budgets
must include all replicas. These limits do not replace the database pool configuration.
