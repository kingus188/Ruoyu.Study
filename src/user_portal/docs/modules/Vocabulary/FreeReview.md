# 学生无计划到期复习

With no active plan, Today shows the due count. **开始复习** opens free review, and **去设置词书** opens **学习计划**. Without due words, **去设置词书** is the only action. 历史 Completed/Ended 不影响入口。业务与判分契约见 Student [FreeReview](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/FreeReview.md) 和 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)，不生成计划日、计划进度或打卡；已有计划仍走[每日学习](./DailyLearning.md)。

## 授权 BFF

浏览器只调用 User Portal `/api/vocabulary`，两新路径需要认证账户关联路径中的学生。

| 方法与路径 | 参数 |
|---|---|
| GET `students/{studentId}/reviews` | query 严格 `localDate=yyyy-MM-dd` 和 `tzOffsetMinutes=-720..840` |
| POST `students/{studentId}/reviews/next` | 相同 query，JSON 对象规范为空 `{}` |

非法/空 GUID、重复日期/偏移/查询 studentId、错误日期与偏移返回400；未认证401、无关联403且不调用 Student。BFF只重建白名单路径/查询与空对象，丢弃 actor、teacherId、studentId、mode 及未知字段。复用已注册无凭据 StudentVocabulary HttpClient，不转浏览器 JWT 或 Identity 凭据。

reviews只返回 studentId/localDate/allDue，响应学生须与请求一致，到期数须为非负整数。日期以 Student 返回的合法 `yyyy-MM-dd` 北京业务日为准；浏览器日期只是兼容提示，不要求与服务端日期相等（[ADR-0025](../../../../../docs/adr/0025-server-learning-calendar.md)）。next只返回 status/question 或 status/reason；自由题须为 Review。Question and answer shapes follow
[DailyLearning BFF](./DailyLearning.md#bff), including all three linked review types. Choice questions carry
four unique valid GUID optionId/text pairs. Spelling questions return a saved scalar/null
pattern with at least one blank. Unknown directions, invalid patterns and
fill questions carrying options fail with 503. Correct answers, hidden letters, Lexarbor IDs and
extra metadata do not enter pending-question responses. All next-question and shared answer
responses, including 401/403/400, have `Cache-Control: no-store`.

done仅接受 no-due-reviews 与 no-reviewable-due-cards。无效响应、网络和超时为固定503；预期400/403/404/409/410/503保留状态及已知脱敏 code，取消继续传播。作答复用原授权 answer，不要求 planId，不放宽题目归属；letters 原样转发，由 Student 检查空白数和判分。仅判分后显示正确项或完整单词，成功结果严格白名单且重试保留 Student 的已保存结果。

## 页面与竞态

today 返回无Active后读取只读 reviews，不把404学生不存在当作无计划。无到期显示“暂无到期复习”，不提供开始入口；有到期但无法定位出题说明这些词现在还出不了题，并提供 **去设置词书**，不能表示全部完成。四选项、不认识、用时、原答案载荷重试以及[专注答题层](./DailyLearning.md#专注答题层)沿用每日学习；层顶部显示剩余到期数。Free review has no daily check-in requirement.

reviews/next遇409 Active已存在会有界刷新到既有今日流程；不会补写计划日。自由题签发后新建计划，原题仍保持自由题事实、可以作答；刷新显示新计划真实快照，不推算进度。已判分题在同学生刷新/下一题503或404后保留结果及正确答案，正常done时专注层显示完成页。未判分过期题可替换。离开组件、切换学生、退出、卸载清空并取消，迟到响应不能恢复原学生内容。

[每日学习的题目发音](./DailyLearning.md#页面)同样适用：英译中随时可听，中译英收到判分结果后可听；每次手动现取口音并独立取消，不影响自由复习判分或新增打卡。

## 验证与启用

`VocabularyFreeReviewBoundaryTests` 验证实际BFF HTTP授权、规范化、投影、错误与取消；原 answer 专项继续覆盖伪造题目。`node --test tests/frontend/vocabulary-learning.test.cjs` 执行实际 Vue composable/模板，原计划、统计/作业及登录测试继续回归。UserPortal Release build/test 与学生 npm ci/build 必须通过；受控手机/桌面浏览器使用[前端测试入口](../../../../../tests/frontend/README.md)。fixture 不访问真实下游，不代替部署联测。

Portal无数据库迁移、新依赖或配置。先按 Student [升级与回退](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#自由复习升级与回退) 完成全部 Student schema 和二进制升级，再启用此入口。回滚可撤下 Portal 入口，不能因此回退含NULL计划题的Student schema或旧二进制；保留真实题目、作答、卡与日志。
