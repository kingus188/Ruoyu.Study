# 教师查看学生词汇概览

日期统一由服务端按北京时间计算；请求中的时区只保留兼容校验，不改变日期、统计窗口或打卡口径。已有打卡日期不重写，见 [ADR-0025](../../../../../docs/adr/0025-server-learning-calendar.md)。

教师在“日常 → 背单词”的[全班看板](../DailyRoster.md)点开学生，在学生详情中查看“背单词概览”：当前计划参数、控制方、系统内词汇量、四个记忆阶段与全部到期卡。不读取或显示旧计划卡片。没有计划、没有历史卡、学生不存在与读取失败分别呈现；本能力不写学习记录、不发题、不计算领域统计；当前计划区从[计划统计能力](./TeacherVocabularyPlanStatistics.md)读取真实进度与打卡率。

统计口径唯一引用 Student [Overview](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Overview.md)及[ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)。New 仅当前 Active 范围，其他阶段属于全部历史；四项相加不代表计划总词数，系统内词汇量不是真实词汇量估算。

## HTTP 与权限边界

- `GET /api/admin/vocabulary/students/{studentId}/overview?tzOffsetMinutes=0`：成功 `{success:true,data}`，字段及嵌套 Active plan 与 Student Overview 一致（含有序书段 `segments`；旧版 Student 无该字段时按 `bookId`/`unitIds` 视为一本书）。
- `GET /api/admin/vocabulary/students/{studentId}/plan`：复用既有路由及 `{active,latestFinished:null}` 成功合同，读取经相同只读授权与白名单适配，不重复注册端点。
- 先校验 JWT `sub`/NameIdentifier 非空 GUID、TeacherDb 教师身份、英语学科 3 与 IStudentInfoFetcher 管辖学生；拒绝请求不调用词汇下游。未登录 401，无身份/英语/学生权限 403；身份依赖异常失败关闭为固定 503，取消继续向下传播。
- overview 学生 ID 必须非空 GUID；时区默认 0、整数 -720..840，可含空白/正负号，重复（含大小写与相同值）、空或非整数 400。其他客户端 actor/teacherId/studentId 参数不参与授权或出站。
- 使用已有 `StudentService:Url`，只发送规范学生 ID 与唯一 offset，不携浏览器 JWT 或 Identity 凭据。所有成功 DTO 含嵌套计划必须校验形状、枚举与学生归属，再只返回列明字段；未知题目、答案、SQL 等字段丢弃。overview 校验当前计划为 Active，plan 路由仅校验并投影 Active，丢弃上游终态字段并返回 null 占位。
- 明确 HTTP 200 且 success=true 才成功。合法 Student 400/403/404 保留状态与固定中文提示；词库不可用 503 保留已知错误码，其余非200、success=false、畸形数据、归属不符、网络与超时均固定 503。原始异常/正文不返回浏览器。

## 前端与兼容

`VocabularyOverview.vue` 与 `useVocabularyOverview.ts` 由 RecordList 以 `view-mode="vocabulary"` 挂载在全班看板的学生详情抽屉中（打开详情即把该学生设为当前学生；抽屉内单列显示，不显示右栏教学提示），无新路由；该页只显示概览（不显示作业列表，面板关闭按钮隐藏），“作业”“错题”页不显示概览入口，离开“日常 → 背单词”模块即卸载概览。使用 Teacher CSS tokens 及已有 apiFetch，支持 `/teacher/` 前缀；浏览器不直连 Student。

概览仅请求 overview，不为旧计划发额外 plan 请求；词库和当前计划统计仍可独立重试。同学生临时读取失败保留上次成功快照并显示“未刷新”；403/404清空对应结果。切学生、退出、失去英语权限、关闭入口或卸载立即取消与清空；每次请求独立代次，迟到响应不能恢复旧学生数据。离开“日常 → 背单词”模块时卸载面板。作业与审核走各自一级页。

桌面（≥1024px）分两栏：左栏依次为概览卡、当前计划卡和易错词义；右栏为教学提示与统计口径说明。手机为单列，顺序相同。概览卡以大数字显示系统内词汇量与全部到期复习；四个记忆阶段按各自数量占四项总和的比例显示分段条和图例（全零时空条），口径作为说明直接显示在概览卡内，卡片底部一行写当前计划的书名与范围（多本书时按顺序列出各书）、每日与总词数（没有计划时说明历史统计仍保留）。当前计划通过既有词库目录显示书名与按计划原顺序排列的单元名；目录失败保留已读名称，缺失名称显示编号并注明，可独立“重试词书名称”。目录请求同样在切学生、关闭、退出时取消，迟到结果不写回。当前计划卡显示绘制的书封面（第一本书）、“教师安排 / 学生自控”与状态标签（进行中；学习进度达到 100% 时为“新词已学完 · 复习中”）、书名、单元名与开始日期，多本书时按学习顺序列出“书名 · 单元/整本书”；有统计时显示学习进度条（已学 / 总词数与百分比）和打卡天数、打卡率、此前计划已学词数，统计加载、失败重试与计划不存在照原样提示；其下为每日新词、范围（多本书显示“N 本书”）、控制方、计划总词数四项。教学提示说明计划不会因新词学完而结束、要学新内容需追加范围，以及教师调整学生自建计划后转为教师控制。页面不显示概览日期、快照时间或“刷新概览”，概览读取失败时仍有“重试概览”。

调整入口（IKLY0R）：有进行中计划时当前计划卡底部显示整宽的“查看 / 调整计划”，打开日常学习设置详情（`VocabPlanDetailModal`，传入 planId 与当前学生）并直接进入编辑；学生自建的计划在按钮旁说明调整后转为由你控制、学生之后只能追加范围或调高每日新词。保存成功后刷新概览。调整走既有 `PUT /api/admin/vocabulary/plans/{planId}`，学生自建计划保存后转为教师控制，不生成作业卡片。没有进行中计划时显示“去新建任务”，打开新建任务并切到背单词，不在概览里新建计划。交还管理权与修改的规则见[背单词计划 BFF](./TeacherVocabularyPlans.md)。

无新增数据库、迁移、依赖、配置或凭据。撤除本入口与只读适配即可回滚，Student/Homework 的历史保持原主责；词库与统计读取不保证分布式原子快照或实时更新。

## 验证入口

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release
```

HTTP 权限/输入/出站/上游白名单/异常与取消见 `Tests/VocabularyOverviewBoundaryTests.cs`，进程内 Student handler 与独立 InMemory 教师库，不访问真实服务。原编排测试仍运行。

在 Teacher frontend 执行 `npm ci && npm run build`，仓库根执行 `node --test tests/frontend/teacher-vocabulary-overview.test.cjs tests/frontend/teacher-vocabulary-catalog.test.cjs tests/frontend/portal-login.test.cjs`（登录测试还需学生端 npm ci）。专项使用实际 Vue/composable/模板，覆盖忽略终态数据、无计划/卡、错误重试与迟到清空。受控浏览器方法见[前端验证入口](../../../../../tests/frontend/README.md#教师词汇概览)。受控数据不代替真实部署的学生→教师整体演示。
