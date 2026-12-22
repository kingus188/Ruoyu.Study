# 学生词汇计划管理

## Continuous daily learning settings

Current authority: [ADR-0024](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md).

The daily vocabulary task persists independently of Homework. Settings need one to twenty books ([ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md)); the BFF rejects an empty segments list with 400 before calling Student. The student settings page offers an ordered book list and a daily total, and explains when the catalog has no books. There is no end action; legacy end requests return 409 VOCAB_ROUTINE_CONTINUOUS after ownership checks. Teacher-controlled scope may only be expanded by the student. Retired settings are not displayed; GET plan retains only a null latestFinished wire placeholder for cached clients. These rules supersede minimum-scope and end actions described below.

学生端“背单词”入口提供选书、选单元、创建、查看和修改持续日常设置。浏览器只访问 User Portal BFF；每日学习与发题见[每日学习](./DailyLearning.md)，统计与作业卡片见[统计与作业进度](./Statistics.md)。

计划状态与控制权规则引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)；下游 DTO、错误码、整书和省略字段语义引用 [Student VocabularyPlan](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/VocabularyPlan.md)，不在本门户维护第二套规则。创建入口沿用 Student 的 UTC 开始日期，未传时区。

## BFF 契约

所有路径以 `/api/vocabulary` 开头，需要已认证账户及该账户关联的选中学生。

| 方法与路径 | 请求与用途 |
|---|---|
| `GET catalog/books?studentId=…` | 启用词书目录；分类、学段、年级按词库原文在前端筛选 |
| `GET catalog/books/{bookId}/units?studentId=…` | 词书单元 |
| `GET students/{studentId}/plan` | `{active, latestFinished:null}`，只查询当前设置；原样透传 `active.teacherAdjustedAt` |
| `POST students/{studentId}/plans` | `{bookId, unitIds?, dailyNewWords}` 或 `{segments, dailyNewWords}` |
| `PUT plans/{planId}?studentId=…` | `{version, bookId?, unitIds?, dailyNewWords?}` 或 `{version, segments, dailyNewWords?}` |
| `POST plans/{planId}/end?studentId=…` | 兼容拒绝入口；授权与归属校验后返回409，不结束计划 |

选中学生必须为合法非空 GUID。没有选中学生或关联失败返回 403；格式非法、重复查询 studentId、冲突的字段大小写重复、字段类型错误、空词书、每日数量超出 1–200、缺修改版本返回 400。BFF 使用既有 HomeworkJsonParser 重新建立白名单 JSON；等价大小写字段只输出一次。创建与变更固定注入 `actor:{type:"student"}`，客户端 actor、teacherId 和未知字段丢弃。unitIds 按输入顺序保留；省略保持下游语义，空数组表示整书。`segments` 为完整有序书单（[ADR-0019「持续计划」](../../../../../docs/adr/0019-vocabulary-learning-context.md#持续计划)）：1–20 个对象，每个只保留去空白的非空 `bookId` 与 `unitIds`（字符串数组；空数组或 `null` 输出为 `null` 表示整书），书不能重复，未知属性丢弃；与 `bookId`/`unitIds` 同时提交或格式不符返回 400。

修改或结束先调用内部 batch-get，核对唯一计划的 id 和 studentId。外学生计划返回 403，空列表返回 404，异常归属响应返回 503；不发写请求，也不把其他学生的计划返回客户端。结束请求统一返回409；教师控制的计划不能用 `bookId`/`unitIds` 修改；只能提交扩大的 `segments`（原书按原位置保留，只在单元末尾追加或改为整书，新书追加在最后）或提高每日量（与扩大同时提交时可以保持原值），否则 403 且不写下游。BFF 与 Student 均执行限制，浏览器篡改 actor 不能提升权限。

出站专用 `StudentVocabulary` HttpClient 使用已有 `StudentService:Url`，5 秒超时，不携带浏览器 JWT 或 Identity 凭据，不转发原查询字符串。外部路径值编码。成功保留 `{success:true,data}`；下游预期 400/403/404/409/422 保留状态，将已知 code 转为 errorCode 并使用固定消息。超时、网络、异常状态或无效响应返回 503 `VOCAB_UNAVAILABLE`，不含原响应或敏感值。

## 页面行为

The page puts **教材** (books in order, each with a drawn cover carrying its number, then the word total and start date) beside **每日学习量** (the daily total, its new and review halves, and the days one pass of the books takes at that rate). The two cards stack below 760px of content width. The estimate is `totalWords / dailyNewWords`, rounded up; it counts the whole scope, not the words still unlearned. Without a plan, 教材 shows one 选择词书 button. Creating the first plan shows 计划已创建 with 开始今日学习, which opens 今日; later saves and version conflicts show no such button. A saved plan stays visible while it is read again. The save bar states what is missing or unsaved. When a save fails or meets a version conflict, the page scrolls to the reason and keeps the form open.

Open **日常 → 背单词 → 学习计划**. The **教材** section lists the selected books and units. It and the [notebook](./Notebook.md) are visible together. **调整范围** or **选择词书** opens the editor. **保存教材** saves only the scope of an existing plan. **每日学习量** accepts an even daily total from 2 to 400. For example, 50 saves `dailyNewWords: 25`, the target for each group. Previously stored counts use the same conversion. An already scheduled day keeps its actual assignment. A count update sends only the count and version. Before creating a plan, the selected count is held until the first book is saved. For a teacher-controlled plan, the summary displays 老师管理计划 and 追加范围. The student can add notebook words, append scope or raise the daily total. Teacher-assigned units remain checked and locked. The scope-expansion action on the session summary opens the editor directly.

无 Active 时可创建；Active 按学习顺序列出各词书与范围（单元名称、“N 个单元”或“整本书”）、每日数量、总词数快照、控制方和开始日期，并说明新词学完后计划不会结束、想学新内容就追加范围；不展示旧计划卡片。表单的“学习的词书”使用与教师端共用的 `VocabularyScopeBooks`：平时只列计划的书（编号、书名、整本书或 N 个单元），不显示词库目录和单元；点“调整单元”在该书下展开单元，单元显示勾选顺序号并可一键清空回到整本书，“完成 / 收起”折叠；点“＋ 添加词书”在末尾加一本、点“换书”替换该书（保持顺序），这时才出现书名搜索、分类 / 学段 / 年级筛选和只显示书名的书单，已在计划中的书标“已在计划中”不可选；没有书时直接显示书单。手机宽度不横向滚动。单元加载失败在该书下提示并可“重试单元”，不影响页面其他部分。进行中计划的 `teacherAdjustedAt` 是合法 ISO 时间时，卡片显示一行“老师在 M 月 D 日调整了这个计划”（学生本地时区日期，不限时间远近）；为 null、字段缺失或不是合法时间时不显示，不列具体改动或教师姓名，最近结束计划不显示。教师控制时老师安排的书标注“老师安排”，不能换书或移除，老师选的单元不能取消，只能在后面追加单元或“改为整本书”（整本书的书不能再选单元）；可以追加新书（新书可移除）。不合规的单元选择提示原因并禁用保存；没有扩大范围时只能提高每日量。结束按钮不显示；每日量达到 200 显示上限。只有一本书的自建计划沿用 `bookId`/`unitIds` 提交，涉及多本书或教师控制的范围修改提交完整 `segments`。

目录/单元空态有提示；单元读取失败时禁止提交未确认范围，刷新可重试。提交期间锁定表单，双击只发一次。409 重新读取计划并提示核对后操作；刷新失败仍显示可重试错误。切换学生、退出、切换离开背单词组件时取消请求，迟到响应不更新新学生状态。网络失败后不推定服务端未写入，重试前可刷新核对。

## 验证

- UserPortal backend：`dotnet build UserPortal.sln --configuration Release`、`dotnet test UserPortal.sln --configuration Release`。专项 `Tests/VocabularyPlanBoundaryTests.cs` 使用进程内 Student stub 验证鉴权、归属、规范化、固定身份、权限及错误处理；既有测试验证原页面相关 BFF。
- 学生 frontend：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-plans.test.cjs tests/frontend/vocabulary-scope-books.test.cjs tests/frontend/portal-login.test.cjs`；`vocabulary-scope-books` 编译共享词书列表，覆盖默认只显示计划书、调整单元与添加 / 换书 / 移除的事件、老师安排的书锁定与目录为空或失败；执行实际 composable，覆盖范围顺序、状态、教师权限（追加单元与书、改整书、缩小被拦截）、多书出站、冲突、双击、取消与迟到响应；并渲染实际 VocabularyPlans 脚本与模板，验证教师调整行的显示条件、本地日期及切换学生/退出/卸载后不残留。
- 受控浏览器：[测试入口](../../../../../tests/frontend/README.md)。虚构学生与数据验证构建页面，不替代真实部署联测。

新增能力没有迁移；回滚可撤除新入口及控制器，保留 Student 已有计划数据。
