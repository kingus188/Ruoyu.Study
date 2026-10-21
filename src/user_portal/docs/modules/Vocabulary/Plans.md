# 学生词汇计划管理

学生端“背单词”入口提供选书、选单元、创建、查看、修改和结束计划。浏览器只访问 User Portal BFF；每日学习与发题见[每日学习](./DailyLearning.md)，统计与作业卡片见[统计与作业进度](./Statistics.md)。

计划状态与控制权规则引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)；下游 DTO、错误码、整书和省略字段语义引用 [Student VocabularyPlan](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/VocabularyPlan.md)，不在本门户维护第二套规则。创建入口沿用 Student 的 UTC 开始日期，未传时区。

## BFF 契约

所有路径以 `/api/vocabulary` 开头，需要已认证账户及该账户关联的选中学生。

| 方法与路径 | 请求与用途 |
|---|---|
| `GET catalog/books?studentId=…` | 启用词书目录；分类、学段、年级按词库原文在前端筛选 |
| `GET catalog/books/{bookId}/units?studentId=…` | 词书单元 |
| `GET students/{studentId}/plan` | `{active, latestFinished}`，最近结束计划只读；原样透传 `active.teacherAdjustedAt` |
| `POST students/{studentId}/plans` | `{bookId, unitIds?, dailyNewWords}` |
| `PUT plans/{planId}?studentId=…` | `{version, bookId?, unitIds?, dailyNewWords?}` |
| `POST plans/{planId}/end?studentId=…` | 无请求参数；也接受空 JSON 对象 |

选中学生必须为合法非空 GUID。没有选中学生或关联失败返回 403；格式非法、重复查询 studentId、冲突的字段大小写重复、字段类型错误、空词书、每日数量超出 1–200、缺修改版本返回 400。BFF 使用既有 HomeworkJsonParser 重新建立白名单 JSON；等价大小写字段只输出一次。创建与变更固定注入 `actor:{type:"student"}`，客户端 actor、teacherId 和未知字段丢弃。unitIds 按输入顺序保留；省略保持下游语义，空数组表示整书。

修改或结束先调用内部 batch-get，核对唯一计划的 id 和 studentId。外学生计划返回 403，空列表返回 404，异常归属响应返回 503；不发写请求，也不把其他学生的计划返回客户端。教师控制计划只能提高每日量；BFF 与 Student 均执行限制，浏览器篡改 actor 不能提升权限。

出站专用 `StudentVocabulary` HttpClient 使用已有 `StudentService:Url`，5 秒超时，不携带浏览器 JWT 或 Identity 凭据，不转发原查询字符串。外部路径值编码。成功保留 `{success:true,data}`；下游预期 400/403/404/409/422 保留状态，将已知 code 转为 errorCode 并使用固定消息。超时、网络、异常状态或无效响应返回 503 `VOCAB_UNAVAILABLE`，不含原响应或敏感值。

## 页面行为

App 入口位于“日常”一级页背单词内的“计划管理”分区；错题页的上传与列表组件不变。无 Active 时可创建；Active 显示词书、范围、每日数量、总词数快照、控制方和开始日期，最近 Completed/Ended 只读。词书以可筛选卡片单选（筛选隐藏当前选择时仍保留该卡），单元卡片显示勾选顺序号并可一键清空回到整书；所选范围词数按单元 wordCount 求和，标注为约数（服务端跨单元去重）。每日数量提供加减与 10/20/30/50 快捷值，创建时按约数提示预计天数，仅作参考。进行中计划的 `teacherAdjustedAt` 是合法 ISO 时间时，卡片显示一行“老师在 M 月 D 日调整了这个计划”（学生本地时区日期，不限时间远近）；为 null、字段缺失或不是合法时间时不显示，不列具体改动或教师姓名，最近结束计划不显示。教师控制时换书、范围与结束只读并解释原因；每日量达到 200 显示上限。结束使用既有确认弹窗。

目录/单元空态有提示；单元读取失败时禁止提交未确认范围，刷新可重试。提交期间锁定表单，双击只发一次。409 重新读取计划并提示核对后操作；刷新失败仍显示可重试错误。切换学生、退出、切换离开背单词组件时取消请求，迟到响应不更新新学生状态。网络失败后不推定服务端未写入，重试前可刷新核对。

## 验证

- UserPortal backend：`dotnet build UserPortal.sln --configuration Release`、`dotnet test UserPortal.sln --configuration Release`。专项 `Tests/VocabularyPlanBoundaryTests.cs` 使用进程内 Student stub 验证鉴权、归属、规范化、固定身份、权限及错误处理；既有测试验证原页面相关 BFF。
- 学生 frontend：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-plans.test.cjs tests/frontend/portal-login.test.cjs`；执行实际 composable，覆盖范围顺序、状态、教师权限、冲突、双击、取消与迟到响应；并渲染实际 VocabularyPlans 脚本与模板，验证教师调整行的显示条件、本地日期及切换学生/退出/卸载后不残留。
- 受控浏览器：[测试入口](../../../../../tests/frontend/README.md)。虚构学生与数据验证构建页面，不替代真实部署联测。

新增能力没有迁移；回滚可撤除新入口及控制器，保留 Student 已有计划数据。
