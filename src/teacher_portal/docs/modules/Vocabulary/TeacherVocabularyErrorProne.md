# 教师查看学生易错词义与真实历史覆盖

The error-prone component `VocabularyErrorProne` is mounted under 易错词 in the Daily drawer's 学习情况 tab ([teacher word lists](./TeacherVocabularyWords.md)); it reads the drawer's student and falls back to the current student only without one. 它分页显示服务端判定理由、生效阈值、真实作答/错误计数、英译中、中译英、填字母和词性选择正确率与最近作答，以及全局和本词义的状态/作答覆盖起点。即使没有进行中计划或计划已结束，也可查看历史。判定与未知历史语义唯一引用 Student [ErrorProne](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/ErrorProne.md)与 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md#易错词与可验证历史)，前端不重新判定。

## HTTP 与安全边界

`GET /api/admin/vocabulary/students/{studentId}/error-prone?page=1&size=20`。先做与其他学生词汇读取相同的教师身份、英语学科3、管辖学生三步授权，身份依赖异常失败关闭；拒绝请求不调用 Student 词汇统计。规范非空 GUID，page≥1，size1..100，偏移≤Int32；参数省略采用默认，接受整数空白与正负号，空/非整数/重复（含大小写及同值）/越界为400。

出站仅规范学生ID与唯一page/size，使用已有StudentService:Url，不转发浏览器JWT、actor/teacherId或未知参数。仅HTTP200且success=true可成功；白名单校验学生归属、返回page/size、阈值、所有覆盖字段与嵌套item/direction/reasons形状。整数类型依Student合同：页/总数/阈值Int32，作答/遗忘/覆盖计数Int64；比例0..1及nullable保留。每个题型只投影attempts/errors/correctRate，次数为非负Int64，errors≤attempts；比例为有限0..1，且仅attempts=0时为null。旧Student响应缺少 `fillLetters` 或 `partOfSpeechChoice` 时补为{attempts:0,errors:0,correctRate:null}；显式null或畸形对象仍失败关闭。所有未列明题目、答案、选项、字母模式、填入字母、SQL与密钥字段剔除。合法Student400/403/404采用固定错误；500、网络、超时、畸形、归属/分页不符统一固定503，取消传播，不伪装成无数据。

## 展示与生命周期

The BFF also projects `formChoice`, `relationChoice` and `formFill` with the same count validation. Omission means zero attempts for that direction on older Student builds. The dashboard shows a linked type when the student has attempted it.

`VocabularyErrorProne.vue`与`useVocabularyErrorProne.ts`独立加载、分页与重试；概览正常时易错词失败不清空概览，易错词同学生失败保留成功快照并明确标出其页码和“未刷新”。403/404清空结果。翻页请求与刷新均取消上一请求并递增代次；切学生立即清空并回第1页，退出、失去英语权限、关闭面板或卸载取消清空，拒绝迟到响应。

The heading shows “近 N 天 · 共 N 个” and 刷新, whose icon spins while a read is in flight. The meanings sit in one panel, a row each: the word and meaning with the reason chips under them (高错误率 in red, 已记录真实遗忘 in blue, plus an orange 历史数据不足 chip when the meaning's history is insufficient), a short correct-rate bar per direction, three to a line with linked directions wrapping below, and a ring filled to the error rate with the rate inside and “错 错误次数/作答次数” under it. A meaning with no answers shows a grey ring with “—” and “遗忘 N 次”. In a drawer at least 560px wide the word, bars and ring share one line; narrower, the bars move under the word on a light band. The bars carry a 各题型正确率 caption for screen readers so they are not read as error rates. Each bar is coloured by its rate as in the student statistics: below 50% seal red, below 80% gold, otherwise green. Percentages drop a trailing .0 (50%, 37.5%). A direction without answers shows “—” and no bar; its accessible label and the record say “暂无作答”. 总作答与错误、各题型的作答/错误次数、最近作答、遗忘次数、词义覆盖与状态日志放在默认收起的“详细记录” (two groups side by side in a wide drawer)；页级窗口、阈值、全局覆盖与快照放在“判定依据与数据覆盖”, a label/value list. 全局历史不足与词义快照不完整仍直接提示，所有原始事实保留在页面中，时间按浏览器本地格式显示。 Paging shows “第 N / M 页 · 共 X 个词义” only when there is more than one page, and a page change scrolls the heading back under the sticky status tabs. The first read shows skeleton rows; a refresh or page change dims the current rows until the answer arrives. An empty first page with total 0 reads “近 N 天没有易错词义”.

全局覆盖来自完整服务端全集，不由当前页推算；空页仍显示全局历史不足。无覆盖起点显示“无可验证起点”，nullable比例/最近作答显示“暂无作答”，forgetCount=null显示“未知”；recordedForgetCount仍显示肯定已记录次数。无作答但有真实遗忘的服务端入选项正常展示。snapshotIncomplete明确提示快照不完整与键回退。沿用apiFetch、Teacher CSS tokens与`/teacher/`部署前缀，浏览器不直连Student。

无数据库、迁移、依赖、配置或凭据变化，无学习/计划/作业写入；撤除本项端点/区域可回滚且保留Student历史。快照仅代表服务捕获时刻，不保证生产网络SLO、未保存历史补算或真实词汇量估算。

## 验证入口

Teacher backend执行`dotnet build TeacherPortal.sln --configuration Release`与`dotnet test TeacherPortal.sln --configuration Release`。`Tests/VocabularyErrorProneBoundaryTests.cs`用真实BFF HTTP与独立InMemory教师库/Student handler验证权限、输入、白名单、上游失败与取消，不需要PG/S3。

Teacher frontend执行`npm ci && npm run build`。仓库根执行`node --test tests/frontend/teacher-vocabulary-error-prone.test.cjs tests/frontend/teacher-vocabulary-catalog.test.cjs tests/frontend/portal-login.test.cjs`，登录测试需学生端npm ci。文档运行`python3 tests/documentation/check_docs.py`。真实dist手机/桌面受控方法见[前端入口](../../../../../tests/frontend/README.md#教师易错词组件)，受控fixture不替代真实部署整体演示。
