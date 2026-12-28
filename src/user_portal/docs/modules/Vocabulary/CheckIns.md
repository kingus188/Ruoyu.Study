# 学生背单词打卡日历

“日常 → 背单词 → 今日”在今日任务卡下方显示打卡记录，用累计与连续天数鼓励学生坚持。业务口径唯一引用 Student
[CheckIns](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/CheckIns.md) 与
[Vocabulary Learning 术语](../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)（Cumulative Check-in Days、Check-in Streak），
本门户不计算打卡状态。

## BFF 契约

`GET /api/vocabulary/students/{studentId}/check-ins?from=yyyy-MM-dd&to=yyyy-MM-dd&tzOffsetMinutes=0`

沿用[统计与作业进度](./Statistics.md)的只读适配：需要已认证账户并关联该学生（未关联 403，重复 studentId 查询 400），
`from`/`to` 各一次、合法日期、`to` 不早于 `from` 且不超过 62 天，偏移 -720..840（重复或非整数 400），任何非法输入都不调用下游。
BFF 只向 Student 发送规范的学生 ID、所选日期范围与固定 +480 偏移，不携带浏览器 JWT 或其他查询参数。成功响应必须属于该学生，
字段只保留 `studentId/today/firstPlanDate/totalCheckInDays/currentStreak` 与按请求范围逐日连续、状态为
`checkedIn/missed/noPlan/pending/future` 的 `days[{date,state}]`，且连续天数不超过累计天数；其余字段丢弃，
形状、归属或日期不符时固定 503 `VOCAB_UNAVAILABLE`。下游错误沿用统计接口的固定消息映射。

## 页面行为

`VocabularyCheckIns.vue` 与 `useVocabularyCheckIns.ts` 挂在 `VocabularyLearning` 的今日任务卡之后、单元突击之前（桌面在两者下方；有无进行中计划都显示），
答题时随今日区域一起让位（桌面隐藏、手机被全屏答题层覆盖）。

- 摘要条默认折叠月历，有连续记录时大字优先显示“已连续打卡 M 天”，小字显示“累计已打卡 N 天”；没有连续记录时大字显示累计“已打卡 N 天”，小字显示“每一天的坚持都算数”，首次打卡前显示“从今天开始积累”，不显示“连续 0 天”。右侧本周周一到周日 7 个圆点（已打卡点亮，未打卡与无计划灰色，
  今天未完成为描边高亮，未来为虚线）及星期标签。条高约一行。The strip adapts to its own width: below 600 px it drops the badge and the 查看日历 text.
- 点击摘要条展开/收起月历（`aria-expanded`）；首次展开才读取当月。The page scrolls just far enough to show the opened calendar. A calendar opened before the first read returns loads its month when that read arrives. If that read fails, only the message with its retry shows until the retry succeeds. A successful retry returns the keyboard focus to the strip. The month calendar starts on Monday. Day tiles fill each column, about 44 px tall on narrow screens and 52 px when the calendar is wide. A checked-in day has a green fill and a check mark, and checked-in days next to each other in the same week join into one band. A missed day has a grey fill and a short dash. A no-plan day has a faint outline. Future days show only a faint date. Today has a brand-colour ring, and a pulsing dot under the date while today is unfinished. Each tile is read as "N日 state", with "（今天）" added for today. Under the month title the calendar shows "已打卡 N 天 · 未打卡 M 天" for that month, or "这个月还没有打卡" when there are no check-ins. The legend at the bottom uses the tile colours and marks. In forced-colours mode every state keeps a mark or an outline.
  上一月/下一月只能在最早计划所在月与当前月之间切换。When another month is shown, a 回到本月 button appears beside the title. While a month loads, the month buttons stay usable (a new read replaces the one in flight), and the calendar draws placeholder tiles for that month's dates instead of collapsing. When a month button becomes disabled at the first or current month, focus moves to the other month button. v1 不支持点开某天。
- 本周与月份按服务端 `/api/learning/clock` 返回的日期请求，固定北京时间；可见页面每分钟刷新一次。今日快照的打卡状态变化或答题层开关时刷新摘要条与已展开的月份。
- 读取失败显示“打卡记录暂时不可用，请重试”或“打卡日历暂时不可用，请重试”并可重试，不显示原始响应。Without a connection both say “网络断开了，联网后请重试”.切换学生、退出、
  重新读取或卸载时取消在途请求，迟到响应不覆盖当前数据；切换学生收起月历。

## 验证

- UserPortal backend：`dotnet build UserPortal.sln --configuration Release`、`dotnet test UserPortal.sln --configuration Release`；
  `Tests/VocabularyStatsBoundaryTests.cs` 覆盖规范出站、白名单、非法查询不调下游与不安全响应 503。
- 学生 frontend：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-checkins.test.cjs tests/frontend/vocabulary-learning.test.cjs`；执行实际
  composable 与组件模板，覆盖本周请求、摘要条数字与圆点状态（今天未完成、无计划）、月历按需读取与周一对齐、placeholder tiles while loading, month totals, joined check-in runs, 回到本月, 翻月边界、
  刷新、失败重试，以及切换学生/退出/卸载/重新读取后的迟到响应。连续天数与状态判定由 Student 测试覆盖。
