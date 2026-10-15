# 学生每日词汇学习

“背单词”下的“每日学习”提供今日新词、全部到期复习和再学一组。计划管理入口继续独立使用；统计和作业卡片不在本页面。状态与调度引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)，下游 DTO 与判分规则引用 [Student DailyLearning](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md)。没有进行中计划（含已结束）时，仍显示独立到期复习和创建计划入口，见[无计划复习](./FreeReview.md)。

## BFF

需要已认证账户与关联学生；浏览器只访问 `/api/vocabulary`，不直连 Student 或 Lexarbor。

| 方法与路径 | 参数 |
|---|---|
| `GET students/{studentId}/today` | query: `localDate`, `tzOffsetMinutes` |
| `POST students/{studentId}/questions/next` | 同上 query；body: `{mode:"new"\|"review"\|"extra"}` |
| `POST questions/{questionId}/answer?studentId=…` | body: `{optionId\|unknown:true,elapsedMs,localDate,tzOffsetMinutes}` |

每次先以 StudentAuthorizationService 校验账户关联，再用服务端规范 studentId 构建白名单请求。客户端 body 的 studentId/actor/额外字段不透传，浏览器 JWT 与 Identity 凭据不出站。题目 ID 与可信 studentId 同时交给 Student，由其校验题目所有权；伪造他人题目返回 404，不判分。无需也不创建题目读取 API。

日期严格为 `yyyy-MM-dd`，偏移为 UTC 加到本地的分钟数（-720..840），用时为 0..86400000 毫秒。重复 query 或冲突大小写/同名 JSON 字段返回 400；等价 JSON 字段规范为唯一 camelCase；作答必须二选一。出题响应在 BFF 投影题干、种类、方向、到期时间和四个 `{optionId,text}`，丢弃对错元数据；判分后才返回 correctOptionId。ID 当作不透明值，不由文本推断答案。

today 响应原样透传，包括 Student 的 `teacherAdjustedAt`（该计划最近一次教师修改参数的 UTC 时间，未被老师调整时为 null，口径见 [Student DailyLearning](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md)）。

预期 400/403/404/409/410/422/503 保留 HTTP 状态，已知 code 转 errorCode，消息固定且不含原文；其他状态、无效响应、超时与网络错误为 503。复用计划入口注册的无凭据 StudentVocabulary HttpClient 与 5 秒超时。

## 页面

页面以“今日任务”卡片分开显示今日新词已学/目标、范围内复习已完成/要求两条进度和全部到期数；范围外到期不改变打卡要求，已打卡显示完成标记。完成状态与再学一组权限以 today 为准。today 的 `teacherAdjustedAt` 是合法 ISO 时间且在客户端当前时间往前 7 天内（含 7 天整）时，卡片内显示提示条“老师在 M 月 D 日调整了你的计划”（学生本地时区日期）；为 null、字段缺失（Student 尚未升级）、超过 7 天或不是合法时间时不显示，页面其余部分照常。只提示调整日期，不显示改动内容、教师姓名，也不提供已读隐藏；无计划的自由复习页不显示。7 天按客户端时钟计算，不保证与服务器一致。未出题时三个模式入口中只高亮一个建议项（依次为未完成的新词、未完成的范围内复习或仍有到期、可再学一组），仅为视觉提示，不自动出题；已判分后模式入口作为次要切换保留。新题出现时滚动到题目卡。四选项及“不认识”提交后显示正确答案，所选错误项标红，说明“不认识不扣分，蒙错会更频繁复习”只在作答前显示。桌面可按 1–4 选择选项、Enter 进入下一题；快捷键只作用于当前可见的题目卡（计划结束后被隐藏的未判分题不响应），焦点在输入控件时不响应，焦点在按钮上时 Enter 保持按钮本身行为，触屏设备不显示按键提示。客户端记录展示到作答用时，服务端仍按自身时间兜底。

同一时间只发一个请求。作答失败后的重试保留原题与原选项、日期、计时，不偷偷改成另一答案；已判分结果在进度刷新或下一题失败后保留。过期/不存在题目可重新获取；503/网络失败有重试。切换学生、退出、离开每日学习组件会取消请求，并拒绝迟到响应更新新学生。页面不保证离线恢复或客户端计时精确度。

## 验证与回滚

- `src/user_portal/backend`：Release build/test；VocabularyLearningBoundaryTests 通过实际 BFF HTTP 验证认证、关联、规范 JSON、出站安全、错误状态与题目投影。
- `src/user_portal/frontend`：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-learning.test.cjs tests/frontend/vocabulary-plans.test.cjs tests/frontend/vocabulary-stats.test.cjs tests/frontend/portal-login.test.cjs`；实际 Vue composable 与编译器验证取消、重试、幂等载荷与已判分结果保留，并用真实模板验证教师调整提示的 7 天窗口、本地日期、无效值和学生切换后清空。
- 受控浏览器 fixture 与使用方式见[前端测试入口](../../../../../tests/frontend/README.md)；模拟数据验证构建页面，不替代真实部署联测。
- 仓库快速检查与文档检查沿用 AGENTS.md 及 documentation-policy。

无数据库变更。撤除新入口即可回滚，Student 计划与学习记录保留。
