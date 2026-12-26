# 学生词汇统计

学生端“日常 → 背单词 → 统计”提供词汇量、记忆阶段、全部到期复习和分页易错词义。统计不要求当前有计划，不改变每日学习或已判分结果。业务口径与历史覆盖唯一引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)；具体响应分别引用 Student 的[概览](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Overview.md)、[计划统计](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/PlanStats.md)、[易错词](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/ErrorProne.md)。

## BFF 读取契约

路径以 `/api/vocabulary` 开头，均要求认证账户关联请求学生。

| 方法与路径 | 输入 |
|---|---|
| GET `students/{studentId}/overview` | tzOffsetMinutes 默认0，整数 -720..840 |
| GET `students/{studentId}/error-prone` | page 默认1，size 默认20；page≥1、size1..100且分页偏移不超过 Int32 |
| POST `plans/stats?studentId=…` | JSON `{planIds:[非空GUID],tzOffsetMinutes:0}`，原数组1..100，去重保留首次顺序 |

非法/重复查询、冲突大小写字段、同名 JSON 字段与错误类型返回400。等价大小写字段规范为唯一 camelCase；actor、teacherId、未知字段和原查询不转发。所有 GUID 规范化；白名单路径经已有 StudentVocabulary 客户端，不携带浏览器 JWT 或 Identity 凭据。

批量统计先 batch-get 校验全部存在计划的学生归属。外学生计划返回403且不发统计请求；异常 ID、重复计划或无效归属失败关闭为503。缺失计划允许返回 missing；统计响应再次复核归属与 ID 全集，删除竞态允许 missing，新出现而未校验的存在计划拒绝返回。成功只投影消费 DTO 白名单，包括嵌套字段，missing 项仅 planId/missing，不透传题目选项或额外敏感字段。

Each error-prone item includes one count object per direction. The three linked directions use `formChoice`, `relationChoice` and `formFill`, and appear on the page when attempted. Counts are nonnegative Int64 values with errors no greater than attempts;
correctRate is finite and in 0..1, and is null exactly when attempts is zero. The BFF preserves
Student's values without calculating accuracy. An older Student response that omits `fillLetters`,
`partOfSpeechChoice` or a linked direction receives `0/0/null` for the omitted direction on every item. A present null, missing nested field or malformed value fails
the whole response with 503 `VOCAB_UNAVAILABLE`; it never becomes a successful empty result.
Only these three nested fields are exposed: raw answers, submitted letters, patterns, options,
question or Lexarbor IDs and other upstream extras are discarded. Existing ownership, paging,
coverage, error and cancellation behavior is unchanged. This contract adds no learning writes.

未认证401、未关联403；已知下游400/403/404保留状态与固定脱敏消息。统计查询500/VOCAB_STATISTICS_UNAVAILABLE归一503；网络、超时、畸形成功与异常形状均503且可重试。取消传至 HTTP。统计不写学习状态，不新增配置、数据库结构或浏览器直连。

## 显示与隔离

词汇量是系统内掌握词数；新词仅当前范围，其他阶段全部历史，阶段和不代表计划总数。易错词显示服务端阈值与入选依据、真实作答/错误次数、各题型作答与正确率、最近作答、已记录真实“复习→重新学习”次数与窗口总次数。空比例显示“暂无作答”，窗口遗忘总次数为空显示未知，不能变成0。快照不完整明确标记。

The page answers three questions in order: how many words are learned, what to do next, and where the errors are.

- **Overview.** The mastered-word figure sits above a bar of 掌握 / 熟悉 / 学习中. New words belong to the plan, not to the learning history, so they stay out of the bar and appear on the plan line (每组 N 词 · 范围共 N 词 · 还有 N 个新词没学). Beside it, the due-review count leads to daily study with 去今日学习. With nothing due the button is hidden; a student who has not learned anything yet sees it as the first step.
- **Question types.** One tile per question type adds up the errors of the listed error-prone meanings: 英→中, 中→英, 填字母, and 词形词性 for part-of-speech, form choice, relation and form spelling together. A type nobody answered is left out. 最容易错 marks the highest error share among types with at least five answers. The figures cover the meanings the page has read, not the whole learning history.
- **Filter.** Pressing a tile lists only the meanings answered wrong in that type, most errors first; pressing it again or 看全部 returns to the server order.
- **List.** One row per meaning, with 错误次数/作答次数 for each core type. A cell is red from a 50% error share, amber below it, plain with no errors, and “–” with no answers. Wider pages add the total and the last answer day. The column names stay at the top while the list scrolls. Twenty rows show at a time and 再看 N 条 adds more.
- **Record.** Opening a row shows every answered type with its counts and an accessible label holding attempts, errors and correct rate, then why the meaning is listed, the error rate, forgetting, the last answer and where the records start.

The page reads up to 100 meanings at once (`size=100`), so the tiles and the filter normally cover the whole list. 上一页 / 下一页 appear only beyond that, and the tiles then describe the page shown. After a page turn the list heading scrolls back into view.

Coverage follows ADR-0019 in plain words. A null rate reads 暂无作答 and never 0%. A null forgetting total reads 已记录 N 次，总次数未知. A null coverage start reads 无法确定. When global history is insufficient, a 历史数据不足 line stands above the list, including on an empty page; an affected meaning says so in its record. A meaning shown from its key is tagged 释义不完整. 这些数据怎么算, at the end of the page, holds the definitions, the server thresholds, the window, the global coverage starts and the number of unknown state logs. Global coverage comes from the server metadata and is never recalculated from the page.

概览和易错词独立加载/重试，同学生失败保留已有数据并明确未刷新。 A first read shows placeholder shapes; a refresh keeps the shown data dimmed until it returns.

作业列表仅展示普通作业和周期性打卡，不加载背单词参数或统计，不提供旧背单词卡片和每日学习跳转。批量统计 BFF 仍按既有归属边界提供只读响应，日常统计与历史打卡读取保持。

统计页和作业列表请求使用 AbortController 与学生/请求代次；切学生、退出、卸载立即清空并拒绝迟到结果。切换学生同时关闭原作业详情。撤下新统计入口与适配即可回滚，既有计划/学习/作业数据保持原主责。

## 验证

UserPortal Release 构建和完整 WebApi.Tests；`VocabularyStatsBoundaryTests` 覆盖真实 HTTP 认证/归属、规范输入、白名单与错误/取消。前端 Node 测试执行实际 Vue 响应式、模板与取消竞态；`vocabulary-stats.browser.cjs` drives the built page at phone and desktop width；构建页面使用受控 Chrome 手机/桌面验证，说明见[测试入口](../../../../../tests/frontend/README.md)。受控 fixture 不代替真实部署联测。

```bash
node --test tests/frontend/vocabulary-stats.test.cjs tests/frontend/vocabulary-plans.test.cjs tests/frontend/vocabulary-learning.test.cjs tests/frontend/portal-login.test.cjs
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```
