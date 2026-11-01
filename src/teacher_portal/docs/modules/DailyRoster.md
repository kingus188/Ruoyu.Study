# 教师日常：全班看板

教师进入一级页“日常”先看全部管辖学生，而不是先选一个学生。该页顶栏不显示学生切换（`PortalShell` 的 `hideStudentSwitch`），其他一级页仍按当前学生工作。日期统一由服务端按北京时间计算（[ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md)），浏览器时钟不决定“今天”。

统计口径分别引用 Student [CheckIns](../../../services/ruoyu.student/docs/modules/VocabularyLearning/CheckIns.md)、[Overview](../../../services/ruoyu.student/docs/modules/VocabularyLearning/Overview.md)、[ErrorProne](../../../services/ruoyu.student/docs/modules/VocabularyLearning/ErrorProne.md)、[PlanStats](../../../services/ruoyu.student/docs/modules/VocabularyLearning/PlanStats.md) 与[听课日历](../../../services/ruoyu.student/docs/modules/ListeningCalendar.md)。Portal 不计算领域计数，不写打卡、计划日或学习记录。

## HTTP 与权限

| 路由 | 说明 |
|---|---|
| `GET /api/admin/vocabulary/roster` | 每名管辖学生一行：`studentId`、`available`，可读时另含 `localDate`、`vocabularySize`、`dueReviews`、`plan`（与概览相同的白名单计划）、`checkIns`（最近 7 天加今天）、`errorProne`（`total` 与第一页最多 20 个词义的 `wordKey/meaningKey/word/meaning`）、`progress`（`learnedWords/totalWords/learningProgress`） |
| `GET /api/admin/textbook-audio/roster` | 每名管辖学生一行：`studentId`、`available`，可读时另含 `today`、`trackingFrom`、`days`（最近 7 天加今天的 `date/listenedMs/completed/state`）、`monthCheckIns`（本月截至今天的达标天数） |
| `GET /api/admin/vocabulary/students/{studentId}/check-ins?from=&to=` | 单个学生的打卡日历，首尾包含，跨度 1..62 天，供学生详情的月历使用 |

- 名单路由复用教师身份、英语学科 3 的校验，再由 `IStudentInfoFetcher` 取全部管辖学生；没有关联学生时返回空名单且不调用 Student。未登录 401，无教师身份或英语 403，身份依赖异常固定 503；取消继续传播。查询参数（如 `studentId`）不参与授权或出站。打卡路由沿用单学生三步授权，`from`/`to` 必须各出现一次且为 `yyyy-MM-dd`，否则 400。
- 名单在 BFF 内逐人调用已有 Student 只读接口，最多 4 名学生并发：背单词每人读概览，再以概览的 `localDate` 读打卡与易错词第一页；概览失败时仍使用 BFF 服务端北京时间读取打卡历史，保留 `localDate`、`checkIns`，其他统计为 null；全部计划的进度合并为每 100 个一次 `plans/stats`，每个计划的归属必须与概览中的学生一致。听课文每人读本月日历，最近 7 天跨月时再读上个月；日期缺漏或重复视为读取失败。
- 单个学生的概览失败时 `available:false`，但独立可读的打卡历史仍展示，并参与“今天已完成／昨天未完成”筛选；听课日历失败时该行只有 `studentId` 与 `available:false`；概览成功但打卡、易错词或进度失败时，对应字段为 `null`。前端把 `null` 显示为“—”，不当作 0。名单整体保持 200，便于看到其他学生；词汇名单另返回 `unavailableCount`，前端明确提示部分统计不可用。
- 出站沿用 `StudentService:Url`、只发送规范学生 ID、日期与分页，不携带浏览器 JWT 或 Identity 凭据；全部响应 `Cache-Control: no-store`，上游未列明字段丢弃。

## 页面

- 背单词 / 听课文为下划线标签，标签旁显示“昨天 完成数/应完成数”，右侧显示服务端日期。只请求当前标签的名单；切换标签会取消旧请求，读取新标签，避免同时查询两份全班数据。
- 汇总区：昨天完成人数大数字与每名学生的完成头像，未完成的学生列在下方并可“只看他们”；近 7 天完成（达标）人数柱图，今天为斜纹；右侧三个数字同时是筛选（背单词：今天已完成、复习积压、未设置；听课文：今天已达标、近 7 天没听，以及静态的人均每天分钟）。
- 名单默认“需关注优先”，可按连续打卡、已掌握、待复习、易错词、姓名（听课文按近 7 天达标、本月达标、今天时长、姓名）排序。≥1280px 为表格，表头只出现一次星期；更窄时为卡片。每行最多显示两条提醒，按重要性：已 N 天未完成（N≥3）/ 昨天未完成、未设置、复习积压（全部到期复习 ≥ 3 × 每组词数）、易错词偏多（≥6）；听课文为近 7 天没听（已开始记录的日子都为 0，且至少一天早于今天）、昨天未达标。没有提醒显示“正常”。提醒只用于排序和查看，不写入数据。
- 行内“开启”与“调整”打开同一个设置表单（与学生端学习设置同样的结构：学习顺序、① 选择词书、② 选择单元、③ 每组词数），只针对该学生：弹窗只读显示学生，不能改选其他学生，也不显示学科选择；“调整”从该学生当前的词书、单元和每组词数开始修改；没改词书和单元时只保存每组词数，不重读词书范围、保留“新词已学完”标记；学生自控的设置保存后转为教师控制。点行打开学生详情抽屉：背单词分「学习概览」与「生词本」两个标签，学习概览显示打卡月历（可翻到最早计划所在月）与既有背单词概览（计划、记忆阶段、易错词与调整入口），生词本见[教师管理学生生词本](./Vocabulary/TeacherVocabularyNotebook.md)；背单词行内的“生词本”直接打开该学生抽屉的生词本标签，点行默认打开学习概览，上一位 / 下一位保持当前标签；听课文显示共享听课日历与逐遍明细。抽屉可上一位 / 下一位翻看当前筛选结果；打开背单词详情会把该学生设为当前学生，只查看并关闭抽屉不重新读取全班；保存学习设置后沿原有刷新事件重新读取。
- “批量设置”进入选择模式，选中若干学生后“统一设置”（同一个设置表单，从空白开始；弹窗只读列出这些学生，不能在弹窗里增减）：没有设置的学生走 `POST assign`（带有序 `segments`）新开启，已有设置的学生逐个 `PUT plans/{id}`（带读取时的 version）改为同一设置，学生自控的设置因此转为教师控制。逐人显示结果，失败的学生保留选择以便重试；全部成功后关闭。
- “班级共性易错词”列出 2 名及以上学生同时出现的词义，按人数排序，最多 9 个；来源是每名学生易错词第一页的最多 20 个词义。

## 验证入口

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release
```

`Tests/DailyRosterBoundaryTests.cs` 覆盖授权与零下游调用、出站路径与无凭据、白名单、单学生或单字段失败、统计归属不符、跨月读取与打卡日期范围校验。

Teacher frontend 执行 `npm run build`；仓库根运行 `node --test tests/frontend/teacher-daily-roster.test.cjs` 验证提醒、筛选、趋势与共性易错词规则。浏览器验收见[前端测试说明](../../../../tests/frontend/README.md#教师日常全班看板)。受控 fixture 不代替真实部署验收。

## Shared request budget

Vocabulary statistics and listening calendars share one process-wide request budget across all
teachers. `Teacher:Statistics:MaxConcurrency` defaults to 4 (1–32), `QueueLimit` to 64 (1–1024),
and `QueueTimeoutSeconds` to 2 (1–30). The queue limit counts waiting requests; available permits
are acquired immediately. A full or expired queue returns fixed 503, and cancellation
removes a waiter without consuming a permit. The permit covers the complete response body and
is released on transport/body failures. Each replica has its own budget; database pool budgets
must include all replicas. These limits do not replace the database pool configuration.
