# Portal 登录前端验证

只使用仓库已有 TypeScript、Vue 编译器与原生 Node 测试，不新增测试依赖。两个门户仍分别运行 `npm ci`、`npm run build`，确认真实构建退出码。

当前裁图回归：`node --test tests/frontend/conversation-images.test.cjs`。覆盖带会话的当前裁图读取与 URL 回收。

## Sign-in page loading

Run `node --test tests/frontend/portal-workspace.test.cjs` after changing `useWorkspace.ts`, a Portal's `App.vue`, `main.ts` or `workspace.ts`, or the sign-in landscape. It needs only the student frontend's `npm ci`.
After building both Portals, run `node --test tests/frontend/portal-workspace.browser.cjs` with the external Playwright runtime (`NODE_PATH` when needed). It checks on phone and desktop that the signed-in chunk loads after the sign-in page, that signing in before it arrives still opens the page, and that a missing chunk or stylesheet offers a reload that keeps the session.

## Skins

Run `node --test tests/frontend/portal-skin.test.cjs` after changing `ink-paper.css`, `console.css`, a portal `global.css`, a shell, an HTML entry, the skin picker or a page's 日知 or 明窗 layout. It needs only the student frontend's `npm ci` (for TypeScript). It covers the browser-local choice, the inline boot script in all four HTML entries, what makes 日知 and 明窗 schemes of their own (palette, radii, shadows, the rail and their page layouts), rail tokens and scoped skin selectors. See [Skins](../../src/ruoyu.common/docs/bff-shared/FrontendShared.md#skins).

## Homework creation and editing

After building the Teacher frontend, run `node --test tests/frontend/homework-assignment-attachments.test.cjs tests/frontend/teacher-vocabulary-assign-adjust.test.cjs tests/frontend/teacher-list-pages.test.cjs` and `node tests/frontend/homework-forms.browser.cjs`.
The browser check uses the existing external Playwright runtime (`NODE_PATH` when
needed), an owned loopback fixture and the production build; no dependency is added.
It covers 320, 390, 768 and 1280px widths, the editing and creation drawer widths
(creation shows its preview column from 1024px), fixed header/footer visibility, field
overflow, keyboard access to uploads, multiple images, upload locks, link editing,
date-only deadlines, grading changes after submission and cancelling or confirming a reviewed maximum change. It also verifies
that payloads retain the current student and locked check-in windows. Detail/edit headers retain student and grading context, including long names/titles and all three grading schemes; text-only submissions show their real timestamp without a zero-image count. Set
`HOMEWORK_FORM_SCREENSHOT_DIR` to retain screenshots for visual review. All backend
responses/uploads are synthetic; this is separate from real-service, storage and
physical-device acceptance.

Run `node tests/frontend/homework-grading.browser.cjs` with the same external
Playwright runtime to check grading changes in Chromium and WebKit at 320, 390 and
1280px widths. It uses coordinate-based mouse/touch input (without locator
auto-scrolling), repeated mode changes and arrow/Tab navigation on short and long
forms. Frame samples verify fixed header/footer, scroll position and option
geometry; assertions also cover focus, preserved drafts, score validation and all
three create payloads. Set `HOMEWORK_GRADING_SCREENSHOT_DIR` to keep screenshots.
The same synthetic-backend and physical-device limits apply. If only one engine
is installed, set `HOMEWORK_GRADING_BROWSERS=chromium` or `webkit` and report the
unrun engine explicitly; the default runs both.

### Teacher homework review

Run `node tests/frontend/teacher-homework-review.browser.cjs` after the Teacher build,
with the external Playwright runtime on `NODE_PATH` when needed. Synthetic homework
responses drive Chromium at 320, 390, 768 and 1280px through one teacher's review of
several submissions: a rejected grade, leaving with a draft, a dropped connection, a
changed homework, the next submission, a correction, a detail that cannot be read, the
drawer's keyboard, someone else's review or edit in between, slow and lost answers, marks on a weak connection, the browser's Back, the edit form's messages, a teacher of several subjects and a board of several pages. Typing a grade also runs in WebKit. No live data is changed.

### Teacher dialog actions

Run `node tests/frontend/teacher-task-actions.browser.cjs` after the Teacher build,
with the external Playwright runtime on `NODE_PATH` when needed. The owned Daily
fixture also supplies synthetic homework responses. Chromium checks 320, 390 and
1280px layouts, header action-menu keyboard navigation, nested Escape behavior,
delete confirmation/focus/cancel, grading changes before submission, refreshed list and detail labels, compact pending details without empty submission/review sections, pending action locks, Daily save/revoke and
listening student navigation. No live data is changed. Set
`TEACHER_ACTION_SCREENSHOT_DIR` to retain screenshots. Shared confirmation guards
are covered by `homework-assignment-attachments.test.cjs`; build both portals
when changing the shared component. Physical-device and deployed-service acceptance
remain separate checks.

## 教师在线批改自动保存

教师端 `npm ci` 后，仓库根运行 `node --test tests/frontend/teacher-annotation-editor.test.cjs`（无需先构建）。专项编译真实
`ImageAnnotationEditor.vue` 并执行其 setup 与模板：顶栏只有只读的自动保存状态而没有保存按钮；每个批改动作（打勾、撤销）后立即自动提交批注，成功静默、失败提示并显示“未保存”；保存进行中再绘制会合并为一次后续保存并沿用最新 `baseEditToken`；全部保存后切换图片立即发出导航、关闭直接生效，均不再出现放弃确认；自动保存失败时关闭会先重试保存，成功才关闭。画布、图片、toast 与网络均被受控替身替换，不连接真实后端。契约见[一次性作业批阅](../../src/teacher_portal/docs/modules/H/NormalHomeworkReview.md)。

## 学生作业筛选

For student homework presentation, build the student and Teacher frontends, then
run `node --test tests/frontend/homework-cards.test.cjs tests/frontend/student-homework-annotations.test.cjs tests/frontend/student-mistakes-landing.test.cjs tests/frontend/homework-assignment-attachments.test.cjs tests/frontend/vocabulary-stats.test.cjs`.
Run `node tests/frontend/student-homework-details.browser.cjs` with the existing
external Playwright runtime (`NODE_PATH` if needed). Chromium/WebKit checks at
320, 390 and 1280px cover compact grading, long titles/URLs, image/link groups,
keyboard preview and reference navigation, fixed header/footer, all grading modes,
legacy empty fields, actual zero versus missing scores, image limits and check-ins.
Set `STUDENT_HOMEWORK_SCREENSHOT_DIR` to retain images for visual review. The owned
loopback fixture and intercepted external link use synthetic data; no real backend
or physical-device acceptance is implied. Re-run `homework-forms.browser.cjs` for
the Teacher consumers of the shared attachment component.

Run `node tests/frontend/student-homework-submit.browser.cjs` after the student build,
with the same Playwright runtime, for the submission panels. Chromium and WebKit at 390
(touch) and 1280px choose, reorder (buttons and dragging), enlarge, replace, remove, paste
and drop synthetic pictures, then check a failed upload, the submitted order, the receipt
and a check-in.

学生端执行 `npm ci && npm run build`，仓库根执行 `node --test tests/frontend/homework-cards.test.cjs tests/frontend/student-mistakes-landing.test.cjs`。日期按本地自然日转换边界，专项覆盖跨夏令时、90 天上限、筛选与分页、状态总计、无学科参数、刷新保留范围和过期响应隔离。

`node tests/frontend/homework-fixture.cjs` 服务真实学生构建与虚构 BFF 响应，输出动态 loopback 地址。使用虚构账户/密码登录，检查作业默认 14 天、最近一月、自动日期筛选、无学科/汇总/查询按钮、状态总计和两页列表；切换学生后恢复默认范围与全部状态。`POST /__homework_control` 可设置 `fail` 和 `delay`，`GET /__homework_evidence` 返回仅虚构作业查询和错误计数，不记录凭据。此项不访问真实服务，不替代后端授权和真实 PostgreSQL 查询验证。契约见[查看与提交](../../src/user_portal/docs/modules/Homework/ViewAndSubmit.md)。

## 学生作业批注

学生端执行 `npm ci && npm run build`，仓库根执行 `node --test tests/frontend/student-homework-annotations.test.cjs`。执行真实 `HomeworkDetail.vue` 与共享 `HomeworkAnnotationOverlay.vue`：已批注原图的缩略图和全屏预览携带当前 Annotation Document，叠加层跟随预览缩放；无批注图片与打卡照片保持原图；画布分辨率随缩放提高且不超过 1600 万像素。契约见[一次性作业提交](../../src/user_portal/docs/modules/Homework/NormalHomeworkSubmission.md#教师批注)。

## Image preview gestures

After `npm ci` in the Student frontend, run `node --test tests/frontend/image-preview-gestures.test.cjs`
from the repository root (no build needed). It executes the real shared `ImagePreview.vue`,
`useSwipeTrack.ts` and `useFrameTransform.ts`. A one-finger drag moves the row of pictures with the
finger and turns the settle transition off. Moves within one frame produce a single transform write
and never re-render the template. A drag towards no picture gives less and less, and a pending frame
cannot overwrite the way back. A page turns after 64px or a quick flick, unless the finger was on its
way back. Both pictures stay mounted until the row has arrived. A finger that lands on a moving row
takes it over where it is. A zoomed picture stops at its edges. A second tap in the same place zooms
in there, and another two go back. The arrow keys, Home and End turn pages and + − 0 zoom. A swipe may
start on the pager or the toolbar. A tap that catches a moving row only stops it. Turning the phone keeps
the zoomed part in the middle. A pinch under 100% springs back. Pinch zooms around the finger
midpoint, two fingers pan together, and the remaining finger keeps dragging. The toolbar/overlay
`scale` updates when the gesture ends. The original stays with its picture, and the pictures beside
the current one wait until that has loaded. Neither the preview nor the Teacher annotation editor uses `backdrop-filter`. A tap or click on the
dark area around the picture closes the preview. Taps on the picture, pans and swipes, pinches
(even when the last finger lifts over the dark area), long presses, cancelled touches and mouse
drags released there keep it open. The editor's
frame-batched pan and pinch are covered in `teacher-annotation-editor.test.cjs`. Stage elements and
animation frames are controlled stand-ins; real-device smoothness remains a manual phone check.

`node --test tests/frontend/back-close.test.cjs` runs the real `useBackClose.ts` against a small history: Back takes away one open layer at a time, questions and practice windows included.

`node --test tests/frontend/image-preview-slide.test.cjs` executes the real `ImagePreviewSlide.vue` and `MistakePhoto.vue`:
the small picture stands in at the size of the large one, a failure is reported in place with a
retry, a slide out of view waits for its turn and tries again when it comes into view, and a picture
its parent reads itself is asked for once.

## Exam archive upload progress and viewer paging

After `npm ci` in the Student frontend, run `node --test tests/frontend/exam-archive-upload-swipe.test.cjs`
from the repository root (no build needed). It executes the real `ExamArchive.vue` and the shared
`worksheetPages.ts` uploader with controlled network responses. The uploader reports every page: its
start, the bytes sent and the receipt that stores it; a page kept from an earlier attempt reports only
the receipt. Saving an exam shows the share of the whole set sent beside the save button, the page
being sent with its own percentage and the stored pages with a check, then 照片已传完，正在保存…; a
failed upload keeps the selected pages and hides the progress. The page follows a horizontal touch
swipe on the viewer, which turns one page and stops at either end; short, mostly vertical, cancelled and second-finger touches
and mouse drags do not. A click that follows a swipe never acts on the viewer, and that guard ends
with its gesture. Network, child components and DOM-only APIs are stand-ins;
`exam-archive.browser.cjs` remains the production-build check.

## Textbook audio

Run `npm ci && npm run build` in `src/user_portal/frontend`, then from the
repository root run `node --test tests/frontend/textbook-audio.test.cjs` and
the existing vocabulary-learning/login regressions. The focused Node tests
execute the actual Vue composable and compile/render the production SFC
with controlled HTTP and an Audio substitute. They cover no-plan document,
pruned-tree and node-audio directories, the Unit playback queue started from a
Unit card, a Section chip or a single recording and continuing from each,
continuous Unit playback and its wrap loop with one pass per recording per
iteration, manual mode and the single-track loop override, the remembered
choice and resume, next-recording preparation (link prefetch of the wrap
target, its best-effort expiry refresh, and page-memory audio buffering with
its size and save-data gates), the network-free `blob:` switch with its
fallback, link fetches retried with backoff without pausing the element, Media
Session intent across automatic switches, background-interruption resume
attempts and pageshow/visibility/Page Lifecycle recovery, listening measurement and
reporting with the Unit as pass scope, the shared media element and its tap
unlock, previous/next wrapping inside the Unit, strict same-origin playback
links, selection and lifecycle races, one renewal, latest pause/seek/stop
intent, stale media events, play refusal and accessible labels.

With the existing external Playwright runtime on `NODE_PATH`, run
`node tests/frontend/textbook-audio.browser.cjs`. It starts and stops its own
dynamic numeric-loopback fixture and isolated Chromium pages; no product
dependency is added. The actual production build and native HTMLAudioElement
decode/play a generated MP3 through the fixture's same-origin content route at
360×800, 390×844 and 1440×900. The check covers the 听课文 module entry,
continuous Unit playback with its wrap loop and listening reports, the prepared
next-recording switch and buffered audio, book and
Unit cards, resuming the remembered Unit on return, the folded picker with a
docked player, manual pause/seek/speed/single-track loop, keyboard activation,
previous/next wrapping inside the Unit, empty and failed directories, expiry
limits, student/leaving/logout release, privacy and overflow. Set
`TEXTBOOK_AUDIO_SCREENSHOT_DIR` to save screenshots for pixel inspection.

For interactive inspection run `node tests/frontend/textbook-audio-fixture.cjs`,
open its printed loopback URL and log in with a synthetic `fixture-account`
and any synthetic password. In “日常 → 听课文” choose 教材甲 and Section A
(two recordings), Section B (one) or Unit 1 (all three, looping the Unit
queue and wrapping from the last recording to the first). `POST /__control` with JSON can set
`scenario` to normal/empty/forbidden/missing/failure/link-failure/expired,
`delay` for node audio responses and `linkDelay` for playback responses
(milliseconds). `{ "reset": true }` restores defaults. `GET /__evidence`
records only path/method/student, media credential/token-presence booleans,
counts and the synthetic listening-report bodies (session, student, bearer
presence and progress fields), never links or credential values. Stop only your own fixture
process and close its pages.

The tone's provenance is in `fixtures/textbook-audio/README.md`. Native
Chromium media against controlled loopback responses is separate from
Audio-substitute lifecycle evidence. Neither proves real SignaCore,
Doctheca/storage deployment, physical-phone/iOS/Safari/Firefox playback,
offline use or immediate link revocation. Full-chain acceptance is the
[real deployment case](../../docs/deploy-test/TextbookAudio.md); the
[capability](../../src/user_portal/docs/modules/TextbookAudio.md) defines that
boundary.

仓库根执行：

```bash
node --test tests/frontend/portal-login.test.cjs
```

学生端 `npm ci` 提供编译器与 Vue 依赖。专项执行实际共享脚本、编译模板和两份 useAuth，覆盖两种方式/密码原样、0/1/多学生及科目/存储一致、既有恢复/退出/401、每次发现/密码回退、严格停用识别、确认发送计时和重复提交。受控定时器及 deferred fetch/JSON 验证关闭/重开/成功/卸载、输入/方式/账户变化、独立请求和旧 finally；实际两端成功初始化只能发生一次，旧登录不能覆盖新账户。此项不替代浏览器布局或真实 SignaCore 联测。

## Portal 会话自动续期

仓库根执行（学生端 `npm ci` 提供 TypeScript）：

```bash
node --test tests/frontend/portal-session-refresh.test.cjs
```

专项执行实际共享 `sessionRefresh.ts`，只替换存储、网络和 Web Locks，覆盖两端请求形状与轮换写入、拒绝/暂时失败/畸形响应、无 refresh token、同标签页单请求、跨标签页锁后复用、已消费 token 的轮换竞态、退出与换账号后的迟到结果、401 只重试一次、取消不登出以及 60 秒提前续期；并执行两端实际 `useAuth`，验证恢复会话时经本站续期 URL 续期后读取 `/me`、被拒绝时只清除本站凭据而暂时失败时保留、`apiFetch` 遇 401 续期后重发原请求；换票期间 `isRestoringSession` 为 true，结束后与登录态在同一次渲染内切换，access token 仍有效时不进入该状态；并渲染实际 `LoginLanding`，确认恢复中禁用登录按钮并显示提示。另验证没有资料缓存时 `/me` 成功即进入登录态并写回缓存、`/me` 失败保持未登录，`/me` 进行中退出登录不被迟到结果恢复、换账号登录后保留新账号资料，以及 `/me` 10 秒未响应即中止并保留缓存会话。`portal-change-password.test.cjs` 让续期被拒绝，以保持过期即退出的既有断言。契约见 [ADR-0020](../../docs/adr/0020-portal-browser-session-renewal.md)。

## 本地受控浏览器

两个前端分别直接 `npm ci && npm run build` 后，以已有外部 Playwright runtime 的 `node_modules` 设置 `NODE_PATH`，运行：

```bash
node tests/frontend/portal-login.browser.cjs
node tests/frontend/portal-agent-resilience.browser.cjs
```

The resilience runner uses the same local login fixture. It checks both portals when storage or cross-tab messages fail and Chat selection cannot be published. It verifies login, navigation, reload and logout without a live Chat service.

Runner 自启/停止数字 loopback 动态端口 fixture，使用独立 Chromium contexts，检查真实生产构建的 `/`、`/teacher/`，在360×800、390×844和1440×900验证密码回退/启用短信/停用403、发送失败/确认计时、键盘Enter/标签/焦点、关闭按钮/Esc/遮罩/移动抽屉拖拽、成功后清空和无横向溢出。可设 `PORTAL_LOGIN_RESULT` 保存仅路径/字段名/凭据存在布尔值的JSON，`PORTAL_LOGIN_SCREENSHOT_DIR` 保存无已输入凭据的截图。真实抽屉触摸处理使用受控事件；这不是物理手机/键盘验收。

交互检查可运行 `node tests/frontend/login-fixture.cjs`，打开其系统分配端口，使用虚构账户和虚构密码。fixture 只服务本地真实dist及内存BFF替身，不转发下游、不配置账户。`POST /__control` 可按 `portal:user|teacher`（省略则全部）设置 `smsLoginEnabled`、`capabilityScenario:success|failure|malformed|invalid|network`、`capabilityDelay`、`sendScenario:success|failure|502|invalid|network|disabled`、`sendDelay`。每次响应捕获当前受控状态；改变USER不会改变staff选项。登录原 `scenario:success|failure|502|invalid|delay|401` 保留，增加仅短信的 `disabled`；原修改密码控制与路由保留。`GET /__evidence` 只记录请求路径、字段名、凭据存在/空格保留布尔值与错误计数，不记录输入值。

可使用 `PORTAL_FIXTURE_DIST_ROOT=/absolute/snapshot` 指向自有 `user/teacher` dist快照，避免其他构建改写输出。只关闭自有fixture/context。此浏览器替身证明前端行为；synthetic provider→真实两个Portal的配置应用、状态/错误和无初始化边界由后端共享及两host `LoginOptionsBoundaryTests`/`SmsDisabledCancellationTests` 证明，两者不可混称。它们都不证明真实短信、实际账号准入、内网部署或物理设备已验收；操作者仍需先部署兼容provider/后端并检查密码及教职userId映射就绪。完整非保证见[共享合同](../../src/ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明)。

### Password fields

After building both portals, run `node --test tests/frontend/password-field.test.cjs tests/frontend/portal-login.test.cjs tests/frontend/portal-change-password.test.cjs`, then `node tests/frontend/password-fields.browser.cjs` with the existing external Playwright runtime on `NODE_PATH` when needed. The browser check runs both production portals at 320, 390 and 1440px, exercising pointer and keyboard reveal/hide, portal-brand focus rings, field geometry, password-manager attributes, real login/change-password payloads, method switching, close/reopen masking and busy locks. The shared `login-fixture.cjs` supplies only synthetic accounts and responses, records no credential values, and proves neither real password changes nor physical-device behavior.

## 学生词汇计划

仓库根执行 `node --test tests/frontend/vocabulary-plans.test.cjs`，先在学生端 `npm ci`。专项使用实际 useVocabularyPlans 与 Vue 响应式，替换 HTTP 与生命周期，覆盖有序单元（老师单元不能取消、整本书锁定）、单元失败只在词书列表提示并可重试、创建/修改/结束、Active/Completed/Ended、教师权限、错误重试、409 刷新、双击与学生切换/退出/卸载后的迟到响应。

学生端 `npm run build` 后运行 `node tests/frontend/vocabulary-fixture.cjs`；打开动态 loopback 地址，用虚构 `fixture-account`/任意虚构密码登录。点击一级导航“日常”→“计划管理”，选择词书甲和单元创建、修改或结束计划；点击学生名称切换到乙，检查教师计划只能提高每日数量、无法修改词书与结束。`POST /__control`、JSON `{ "conflict": true }` 模拟下一次修改遇到教师接管与 409，核对重新读取后的版本和只读限制；`{ "fail": true }` 模拟 503，改回 false 后重试。`/__evidence` 仅记录字段名和虚构计划状态，不记录凭据值。检查手机宽度布局、最近结束只读、退出清空与“错题”页上传/处理中列表入口；停止自有服务并关闭自有标签页。此 fixture 不连接真实后端，也不代替 HTTP 权限专项测试或部署联测。

## 学生每日词汇学习

在仓库根执行 `node --test tests/frontend/vocabulary-learning.test.cjs`（先在学生端运行 `npm ci`）。测试执行实际 Vue composable 与 SFC 编译器，覆盖判分结果保留、同题载荷重试、日期与时区、取消及迟到响应。

学生端 `npm run build` 后运行 `node tests/frontend/vocabulary-learning-fixture.cjs`，日志给出动态 loopback 地址；仅使用虚构账户和学习响应，Chrome 可验证登录、新词/不认识、复习/答错重现、打卡、再学一组、410、503 和计划入口。`POST /__control` 可设置 reset/noPlan/expired/fail/failToday/reviewRepeat，`GET /__evidence` 可查看请求模式与判分次数；不访问任何真实下游。模式入口打开全屏专注答题层：在 375×667、390×844 与桌面宽度核对顶栏、底部导航和今日卡片被覆盖，层顶只有 ✕ 与当前模式进度，题目、选项与底部操作一屏放下且题目区无需滚动；判分只由选项勾叉表达，无额外提示条，底部同一位置由“不认识”换为“下一题”。先完成今日新词，点击下一题后核对完成页的作答/答对数与“继续 · 复习到期词”“返回今日”；完成复习后完成页显示已打卡并提供“继续 · 再学一组”。✕、Esc 或“返回今日”退出后今日卡片进度已刷新，未判分题不提交。503 后重试保留反馈，新题成功才替换。reviewRepeat=true 可继续发复习题。未判分题不能跳题，extra 权限仍由今日快照决定。教师调整提示：`POST /__control` 的 `teacherAdjustedDaysAgo`（天数）或 `teacherAdjustedAt`（ISO 字符串、null 或非法文本）同时写入 today 与计划 `active` 的 `teacherAdjustedAt`，reset 后恢复为不返回该字段（模拟 Student 未升级）；在手机 390×844 与桌面下核对每日学习 7 天内显示、超过 7 天/null/非法值不显示、自由复习不显示，计划管理（学生乙的教师计划）有值即显示，退出与切换学生后不残留。停止 Node 进程即可清理。

发音受控验证：`POST /__control` 设置 `audioStub: true` 后重新载入页面，fixture 只在返回的 HTML 中安装 Audio 替身；`window.__audioEvidence` 只存 play/pause/clear/load 事件，不存URL。`audioScenario` 支持 ready/stale/missing/failure/locked/play-rejected/media-error，`audioDelay` 是响应延迟毫秒，`direction` 可强制 EnglishToChinese/ChineseToEnglish；reset 恢复默认（不安装替身）。英译中题一显示即单次尝试en-US，判分后不重播（仅显示时被浏览器拒绝播放才在判分时补一次）；题干旁手动英/美按钮只取对应locale，stale正常播放；中译英与填字母作答前无按钮、不请求发音，判分后显示，并在答对/答错/不认识结果到达时单次尝试en-US，早于快照完成；已成功手动播放则跳过，在途手动请求优先，手动点击取代自动请求。手机390×844与桌面1365×900分别检查两方向、按钮Enter仅播放、提示polite区域约3秒清空、不溢出、发音延迟仍可作答/下一题、连续点击保留最后一次、切题/切学生/退出/卸载释放。Node专项用Audio替身覆盖play拒绝（模拟NotAllowedError）、error事件、迟到回调、一次锁存、英译中显示即读且作答不打断、显示时拒绝播放（仅NotAllowedError，含判分后才返回的拒绝）的单次判分补读、手动优先与自动失败不改变已有提示/原3秒计时，并断言storage/console无URL。关闭audioStub时同一fixture的/__audio/ready或stale返回既有合法合成MP3（原生解码与Range），可检查实际桌面Chromium播放、快速下一题停止与自由复习。真实手机与iOS Safari首次自动播放拒绝/手动恢复须单独记录；桌面Chromium和手机视口模拟均不能替代物理设备验收。fixture的 `/__evidence` 记录locale/请求路径/判分次数，不记录链接或凭据。不连接真实Lexarbor音频，不代表真实手机媒体策略/S3播放或部署验收。

Vocabulary-layout browser coverage runs with `node tests/frontend/vocabulary-phrases.browser.cjs` after the student build, using the existing external Playwright runtime (`NODE_PATH` when needed). It starts and stops its own loopback fixture and Chromium, checks daily/free review, the desktop in-page study card beside the rail (full-screen below 1024px), whole-word rows, compact-height recovery, punctuation/Unicode, cross-word inputs and scoring, with known and entered letters sharing Inter, each blank a separate tile and each word its own chip. Choice cases cover both directions, wrapped options, correct/wrong/unknown results and short mobile/desktop heights, checking that no instruction line sits above the prompt, that the prompt stays reachable and the fourth option's bottom border remains visible above the fixed actions after scrolling or focus. Keyboard cases separately change the visual viewport while keeping the layout viewport tall, including a nonzero offset, first/middle/last blank focus, reachable question boundaries, fixed actions, scored audio/answer and restoration after dismissal. Set `PROTOTYPE_SCREENSHOT_DIR` to save screenshots. The same fixture accepts `fillExample` values `phrase`, `five`, `apostrophe`, `hyphen`, `long`, `unicode` or the default `single`; reset restores `single`. This uses synthetic responses and does not establish physical-device or live-service acceptance.

FillLetters verification uses the same learning test and fixture. The native Node test mounts the real SFC with Vue on an in-memory element host and exercises focus, letter/paste/Backspace events, composition, supplementary and simple-case pairs, exact original-case retry payloads, duplicate submission, all three results, daily/free audio unlock, keyboard and lifecycle cleanup. Existing multiple-choice cases remain in that suite.

After a fresh student build, POST `/__control` with `{ "direction": "FillLetters", "reviewRepeat": true, "audioStub": true }`; for free review also set `noPlan: true`. The fixture issues `conversation` (12 letters, five blanks), without options or the complete word before scoring. Paste `NeStO` for Correct, `Xesto` for Wrong, or choose “不认识”; the scored response supplies the full word and audio unlock. `answerDelay` sets a response delay in milliseconds for duplicate-click and student-switch/late-result checks. Evidence records only action field names and counts, never typed letters. At 375×667, 390×844 and desktop width, check no horizontal scroll, focus/advance/Backspace/paste, “不认识” and “提交” side by side in the fixed answer slot, the focus layer following a reduced visual viewport (resize the viewport height) with “提交” still visible, result colors and both system color schemes. The existing portal uses the same theme tokens in both schemes. A controlled resized viewport does not prove real mobile keyboard behavior or deployment acceptance; those remain on the parent rollout task. Stop only the owned fixture and close its tab/profile.

## 学生词汇统计

学生端 npm ci/build 后，仓库根执行 `node --test tests/frontend/vocabulary-stats.test.cjs`；实际 composable 与模板覆盖全局/词义历史不足、nullable次数/比例、分页/失败重试、普通/周期作业和拒绝旧任务类型和学生切换/退出/卸载迟到响应。运行 `node tests/frontend/vocabulary-stats-fixture.cjs` 获得动态 loopback 地址，只用虚构登录；检查“日常→背单词→统计”和一级页“作业”。`POST /__control` 可设 statsScenario 为 normal/empty/insufficient/failure、noPlan、delayStats/delayHomework；真实 Chrome 手机/桌面检查分页、覆盖提示与普通/周期作业。退出自有fixture即清理，不访问真实后端或替代部署联测。

Fill-letter statistics use that same stats fixture and test. Normal shows the 填字母 cell as 1/4; `statsScenario: "zero"` shows 4/4; `insufficient` shows “–” in the row and “暂无作答” in the opened record. At 390×844 and desktop width inspect the group labels of the opened record, rows without horizontal overflow, paging, failed refresh/retry and delayed student/logout isolation. The product has one token palette in both system schemes; the stats fixture query `?fixtureDark=1` applies a fixture-only dark token override to check readability but does not establish a shipped dark theme. This fixture and `vocabulary-learning-fixture.cjs` remain controlled UI replays, not a real deployment or physical-phone acceptance.

`node tests/frontend/vocabulary-stats.browser.cjs` runs the built student page over that fixture with 45 error-prone meanings at 390px and 1280px. It covers the question-type filter, the 20-row steps and their focus, the sticky column names, a record opened from the keyboard, a failed refresh, paging and 去今日学习. Set `VOCABULARY_STATS_SCREENSHOT_DIR` to keep screenshots.

## 学生无计划复习

使用学生端真实构建和 `node tests/frontend/vocabulary-learning-fixture.cjs` 的独立动态 loopback 服务，虚构账户登录后进入每日学习。`POST /__control` 设置 `{ "noPlan": true, "history": "Ended" }`（亦可 Completed）验证历史到期入口；reviewsAllDue=0 验证无卡，unlocatable=true 验证无法出题，activeRace=true 模拟409后切回今日计划。默认两方向交替；不认识/错误保留到期词，再次出现后正确作答减少到期数。fail/failToday验证503及正确答案保留；expired验证410重取。创建计划按钮进入既有管理，统计/作业入口仍独立。

实际浏览器用独立用户配置检查手机与桌面布局、四项未判分无正确标记、答后正确项、空态/无法出题、409、创建计划、离开/切学生/退出清空；GET /__evidence只记录虚构请求字段、计数与状态，自由作答不增加learned/reviewed。fixture不连接真实Student/Lexarbor，不能代替整体部署演示。停止自有Node服务与浏览器即可清理。

## 教师易错词组件

`VocabularyErrorProne` is mounted in the Daily drawer's 学习情况 tab.教师端 npm ci/build 后，仓库根运行 `node --test tests/frontend/teacher-vocabulary-error-prone.test.cjs`：实际 Vue/composable/模板覆盖服务端理由/阈值、双向 nullable 比例、真实遗忘、全局/卡级覆盖、空页不足、快照键回退、分页/retry 与学生切换/退出/关闭/卸载的迟到响应。

## 教师作业列表与计划状态

Teacher frontend 先 `npm ci && npm run build`，学生端 `npm ci`（登录回归需要）；仓库根运行 `node --test tests/frontend/teacher-vocabulary-progress.test.cjs tests/frontend/portal-login.test.cjs`。专项编译真实 RecordList 与 useAuth，断言作业请求的迟到/取消、三分类注销零 unhandled、普通/周期详情保留、拒绝不支持的旧背单词作业，以及计划状态标签（范围学完为“新词已学完 · 复习中”）。

## 教师修改计划时保持单元范围

教师端 npm ci/build 后（登录回归还需学生端 npm ci），仓库根运行 `node --test tests/frontend/teacher-vocabulary-scope-editor.test.cjs tests/frontend/teacher-vocabulary-catalog.test.cjs tests/frontend/portal-login.test.cjs`。`teacher-vocabulary-scope-editor` 编译真实的设置表单 VocabScopeEditor、useVocabulary 与共享词书列表 VocabularyScopeBooks，断言默认只列计划书（不显示单元、目录和书的标签）、原单元按顺序保留、只改每组词数不算范围变化、同书改单元按点选顺序、清空为整书、换书清空并加载新书单元、单元加载失败时未改动的书保留原范围而换过的书不能保存直到重试成功、快速换书与卸载后的迟到单元响应不写回、多本书追加 / 移除 / 不可重复与空词库提示。

## 学习设置的共享词书列表

After `npm ci` in the student frontend, run `node --test tests/frontend/vocabulary-plan-count.test.cjs` for the shared 每日学习量 card: total and halves, days for one pass, stepper limits, invalid amounts, and the amounts offered above a teacher minimum.

学生端 npm ci 后，仓库根运行 `node --test tests/frontend/vocabulary-scope-books.test.cjs`。专项编译真实的 `@shared` VocabularyScopeBooks，断言：没有书时直接显示书单且不能取消；平时只列计划书（书名、整本书 / N 个单元、多本书时的顺序提示），不显示目录、标签和单元；“调整单元”只展开该书单元（顺序号、未命名单元回退为“第 N 单元”、约词数），非当前书先请求选中；“添加词书”出现搜索与筛选、已在计划中的书不可选、选中后先追加再选书；“换书”先选中该行再选书；移除报告行号且只剩一本时不能移除；老师安排的书不能换或移除、老师单元不能取消、整本书不能调整；单元失败在行内提示重试；禁用时不响应。The student and teacher plan tests check separate, versioned count and scope writes.

## 教师指派与学生抽屉

教师端 npm ci/build 后（登录回归还需学生端 npm ci），仓库根运行 `node --test tests/frontend/teacher-vocabulary-assign-adjust.test.cjs tests/frontend/teacher-vocabulary-catalog.test.cjs tests/frontend/portal-login.test.cjs`。专项编译真实 CreateTaskModal 与 useVocabulary，断言：背单词只读取打开时给定学生的计划状态且最多 4 个并发，弹窗里不能改选学生、不显示学科；不修改已有设置时有计划的学生自动移出并提示一次；读取失败仍保留；单名学生调整时表单从其当前设置开始并以读取的 version 保存；开启以有序 segments 调用 assign；切换类型、关闭、学生列表变化和卸载后迟到的状态不写回；`hasActivePlan` 结果显示“已有计划，未指派”；the drawer opens the requested 学习计划 or 学习情况 tab and saves scope changes inside 学习计划；学生控制的设置提示转为教师管理且不显示撤销指派，教师控制的设置确认后 POST revoke 并关闭抽屉。浏览器验收见下面的全班看板 fixture。

## 教师日常全班看板

教师端 `npm run build` 后，仓库根运行 `node --test tests/frontend/teacher-daily-roster.test.cjs`，验证提醒顺序、连续未完成（跳过无安排的日子）、筛选不把读取失败当作完成或未完成、需关注优先的排列、近 7 天趋势，以及听课文严格超过 10 分钟与未开始记录的日子。

浏览器验收运行 `PORT=8344 node tests/frontend/teacher-daily-roster-fixture.cjs`，它在 loopback `/teacher/` 服务实际 dist 与虚构的 6 名学生（固定日期 2026-10-17）。在 localStorage 写入 fixture token 或用虚构账号登录后进入“日常”：确认顶栏没有学生切换；在 1440、1024 与 390 宽度检查汇总、筛选、表格 / 卡片名单与听课文名单，名单下方没有共性易错词和口径说明，无横向滚动；名单没有排序和批量设置。导航“日常”的图标与学生端一致（太阳）。背单词点近 7 天打卡点在该学生卡片内、紧接打卡点下方（连续打卡等数字之上）展开打卡月历，1440 宽度的表格中在整行下方，再点收起；点卡片其他位置不打开任何东西，卡片上的“管理”按钮（有无设置都同一文字），opens 学习计划 with the notebook and scope together，抽屉没有学习概览，不能翻到其他学生；生词本搜索 `library` 可加入、其他前缀会展开填写新释义；学习设置保存后 `GET /__evidence` 中应有一次带 version 的 `PUT`（没有设置的学生为一次 `assign`）。听课文点学生仍打开听课日历抽屉，可上一位 / 下一位。fixture 不连接真实后端，不代替 BFF 边界测试或部署验收。

## Teacher mastered and due word lists

After the teacher `npm run build`, run `node --test tests/frontend/teacher-vocabulary-words.test.cjs tests/frontend/teacher-vocabulary-words.browser.cjs` from the repository root. The composable and template tests cover cancellation, pagination, debounced search, retry, due dates and stages, response validation, access loss and subject restrictions. The Chromium suite opens the roster at 390, 768 and 1280 pixels. It checks repeated activation, focus after retry, keyboard navigation, per-list counts and reading position, clearing old matches and cached records, and focus restoration on close.

In the browser, use the Daily roster fixture above: the 已掌握, 待复习 and 易错词 numbers on a vocabulary card open the drawer's 学习情况 tab on that list (管理 opens 学习计划). At 390 width, check that the sub-tabs stay pinned to the drawer top while scrolling, the search box does not zoom on focus, tapping a row expands each meaning's dates and counts, 加载更多 appends 30 rows and updates 已显示 N / total, searching `lig` keeps only matching words, and there is no horizontal scroll; at 1440 the roster table keeps its layout.

## Teacher reminders (催一下)

After the Teacher and student builds, run `node --test tests/frontend/teacher-nudge.test.cjs` for the
reminder texts, show conditions, link format, environment detection (iOS, iPadOS, Android, WeChat,
WeCom, computers), SMS body separator and daily marks. With the external Playwright runtime on
`NODE_PATH`, `node tests/frontend/teacher-nudge.browser.cjs` uses the Daily fixture to check copying and
今天已催 on a computer, the panel labels on iPhone and Android user agents, the copy-only panel inside WeChat with a
one-line toast, the
roster action column at 1280–1920px, and pending homework and check-in reminders; set
`TEACHER_NUDGE_SCREENSHOT_DIR` to keep screenshots. `node tests/frontend/student-reminder-link.browser.cjs`
opens `?go=` links in the student build, before and after signing in, and checks the landing page, the
opened homework and the cleaned address. Headless Chromium has no share sheet, and opening WeChat or
Messages needs real phones.

## 教师端待审核卡片

教师端分别 `npm ci` 后，仓库根运行 `node --test tests/frontend/portal-pending-record-card.test.cjs`。专项用各自门户的 Vue 编译并服务端渲染真实 RecordCard，断言待审核卡片同时显示学生姓名与 AI 根因摘要（`description`），没有摘要时显示核对提示，错题卡片仍显示原描述。

## Portal 自助修改密码

学生端 `npm ci` 后，仓库根运行 `node --test tests/frontend/portal-change-password.test.cjs`、`node --test tests/frontend/portal-login.test.cjs` 和 `python3 tests/documentation/check_docs.py`；两端分别直接运行 `npm ci && npm run build`，并运行 `./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e`（其 mandatory Mistake provider 仍需隔离 PostgreSQL/S3 与测试 TLS，不能因 skip-docker 假定无需环境）。专项执行真实两份 useAuth/App 编译模板与共享对话框/抽屉，覆盖可见性、恢复、结果表、两字段原文请求、本站退出、清空/隐私、重复及迟到 fetch/JSON、账户与 token 切换、可选抽屉锁定和关闭前动画竞态。

构建后运行 `node tests/frontend/login-fixture.cjs`，访问动态 loopback 的 `/`、`/teacher/`，用虚构账户和密码。如完整仓库检查同时重建 dist，可先把两份已验证 dist 复制到自有目录的 `user/teacher` 子目录，再以 `PORTAL_FIXTURE_DIST_ROOT=/absolute/snapshot` 启动 fixture，确保浏览器只读取稳定输出。fixture 登录与 `/me` 使用真实大小写 `Password`/`Sms`。`POST /__control` 可设置 `{ "authMethod": "RefreshToken", "portal": "teacher" }`（portal省略则两端），刷新核对资格；Password显示按钮，Sms/RefreshToken等不显示。`changeScenario` 支持 success/wrong/weak/required/forbidden/401/502/invalid/network；`changeDelay` 为毫秒。修改响应仅为受控替身，不访问或修改真实密码。

在390×844与桌面逐端检查“我的”页入口/表单不溢出、密码类型与提示；wrong/weak清空可重新输入，延迟时重复、关闭、Esc、遮罩与移动拖拽不能关闭，成功后本站退出并打开登录框。验证成功后可用虚构新密码重新登录；此项只能证明前端跳转，不能证明真实凭据已修改或旧密码失效。`/__evidence` 返回路径、字段名、Bearer是否存在、空格保留布尔值与错误计数，不保留凭据；HTML只记录error/unhandledrejection发生次数，不抑制错误或存错误文本。两端后端实际JWT/非Password拒绝证明在后端专项；跨设备撤销与新/旧密码真实验收留给部署环境。停止自有fixture并关闭自有标签页。


## 两端账号菜单与权限切站

两端分别 `npm ci && npm run build` 后，在仓库根执行 `node --test tests/frontend/portal-access.test.cjs tests/frontend/portal-login.test.cjs tests/frontend/portal-change-password.test.cjs`，再执行 `node tests/frontend/portal-account-menu.browser.cjs`（使用既有 Playwright，必要时设置 `NODE_PATH`）。浏览器脚本自建动态 loopback 服务与独立 Chromium 上下文，运行真实 dist 和既有 `login-fixture.cjs` 的受控响应。

Check both account menus at widths from 320 to 1440 pixels. Verify positioning, keyboard focus, Escape, outside click, profile access and local sign-out. The switch appears only for an explicitly granted dual account with a confirmed learner mapping. Use `PORTAL_ACCOUNT_SCREENSHOT_DIR` for screenshots.

## 两端学生选择器

Build both portals, then run `node tests/frontend/student-selector.browser.cjs` with Playwright available on `NODE_PATH`. The login fixture supplies synthetic rosters in both portals. The scenarios exercise the desktop popover, bottom sheet, short landscape view, keyboard navigation, focus restoration, duplicate names, filtered selections, switching from the profile, and delayed or unsuccessful default writes followed by either retry or a plain switch. They also cover expired sessions, teacher roster refresh during selection or saving, the cached default, empty-roster recovery, keyboard focus after resizing and the desktop grade label in the Mingchuang skin.

## 学生答疑（AI Tutor）

学生端 `npm ci && npm run build` 后，仓库根执行 `node --test tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-rendering.test.cjs` 与 `node tests/frontend/ai-tutor.browser.cjs`。后者使用既有外部 Playwright（需要时设置 `NODE_PATH`）、动态 loopback 端口与独立浏览器上下文，服务实际 dist 和受控同源增量端点。覆盖 320×568、360×800、390×844、768×1024、1024×900、1440×900 的手机全屏沉浸层与门户 inert、桌面页内布局（保留侧栏、无退出按钮）、退出 / 确认 / Esc 回到原页面、单一图片入口、可见等待计时与长等待提示、真实思路摘要及用户控制的折叠、已完成段落 DOM/选区/横向滚动保留、输入中提示与流式光标、回到最新内容、输入框可见性、真实文字 / PNG / 保留全部图片的追问、超预算照片经真实 Chromium 画布的自动压缩（JPEG 重编码后仍在同一预算内且长边不超过 2560px）、详细首片门控、拆分 Unicode、Markdown 与跨片公式暂缓显示、本地数学字体、宽公式/表格/代码的内部滚动、HTML/外部资源阻断、原始回复历史、长回复历史、安全错误 / 明确重试、停止 / 学生 / 离页 / 退出、IME、发送前移除图片、预览释放、滚动与无横向溢出。`PROTOTYPE_SCREENSHOT_DIR` 保存截图；`AI_TUTOR_DIST` 可指定已验证构建的独立快照。

Node 专项执行实际 Vue composable 与 SFC 编译器，以可控文件 / fetch / reader 验证完整消息投影、字符 / 图片 / 消息 / UTF-8 字节边界、部分与完整历史、空 / 非法 UTF-8 / 中断后缀、取消与替代会话迟到回调，以及超预算图片的单次 EXIF 定向压缩（2560px / JPEG 0.85）、压缩后仍超限、能力缺失 / 解码失败 / 空编码结果的降级拒绝与压缩期间取消/换会话丢弃迟到结果。只使用虚构数据，不连接真实 AI / 认证或写入对话；真实手机相机 / 键盘、Safari / Firefox 与部署模型质量另行验收。能力、限制、版本记录和 User Web 运维 smoke 见 [AI 辅导对话](../../src/user_portal/docs/modules/AiTutor/Conversation.md)。

浏览器专项另以不改变 844px 布局视口的方式模拟 380/320/260px 可视高度，覆盖空白/已选图片两种状态、视口偏移、输入/发送/移除位置与键盘收起恢复；此模拟不等于真实手机键盘验收。

## Automatic teacher portal handoff

The focused regression runs actual TypeScript with the existing Vue/Node tools:

```sh
node --test tests/frontend/portal-switch.test.cjs tests/frontend/portal-access.test.cjs tests/frontend/portal-login.test.cjs tests/frontend/portal-change-password.test.cjs
```

After building both portals, run `node tests/frontend/teacher-only-login.browser.cjs` with the existing Playwright runtime. It checks direct teacher admission, the two independent lookup outages, retry, confirmed absence and SSO denial against controlled BFF replies. Set `PORTAL_SCREENSHOT_DIR` to an existing directory to capture the landing and recovery screens.

The complete browser acceptance uses the changed SignaCore checkout and this checkout. Build both frontend applications (`npm run build` in each frontend folder), then start these two owned loopback test hosts in separate terminals. Use absolute paths for the two temporary JSON files, `SIGNACORE_CHECKOUT` and `RUOYU_CHECKOUT`:

```sh
dotnet run --project "$SIGNACORE_CHECKOUT/tests/SignaCore.ExchangeAcceptanceHost" --configuration Release -- /absolute/path/provider.json "$SIGNACORE_CHECKOUT"
dotnet run --project "$RUOYU_CHECKOUT/tests/integration/PortalSwitchAcceptanceHost" --configuration Release -- /absolute/path/provider.json "$RUOYU_CHECKOUT" /absolute/path/consumer.json
```

Wait until each output JSON exists, then from the Ruoyu repository root run:

```sh
node tests/frontend/portal-switch.browser.cjs /absolute/path/provider.json /absolute/path/consumer.json
```

Use the existing external Playwright runtime through `NODE_PATH`; no frontend dependency is added. The consumer host serves production builds and proxies authentication through the actual two BFFs. Their JWT middleware validates real SignaCore signatures, issuer, audience and expiry using its public JWKS. SignaCore's callbacks reach the actual Teacher controllers and role stores. The test uses the existing EF InMemory test provider for membership and a controlled account-to-student fetcher; SignaCore uses its real SQLite schema and issuance/admission logic. The fake SMS sender delivers no external SMS, while real code issuance and OTP verification run.

Four fresh-browser cases start with password or SMS at each portal. All four reach the teacher workspace after one form login. The student entry exchanges credentials once. The teacher-only account menu has no student destination. The loopback `teacher-only-login.browser.cjs` case also verifies a granted account can switch both ways. Unit tests cover rejected exchanges, storage rollback and late responses after account changes.

Ctrl+C both owned hosts after acceptance. Their temporary fixture database/bootstrap files are disposed; remove the output JSON files. No running service, real account, deployment configuration or production database is used.

## Continuous daily vocabulary

The current contract is [ADR-0024](../../docs/adr/0024-vocabulary-continuous-daily-routine.md). Build both portals, then run the vocabulary plan/learning/stats, teacher assignment/edit/progress and homework card Node suites. The production student-build smoke check is `node tests/frontend/vocabulary-routine.browser.cjs`, using the existing external Playwright runtime through NODE_PATH. Its owned loopback fixture covers the mobile/desktop no-plan page, creating settings with a required book and per-group quota without an end action or review-only option ([ADR-0026](../../docs/adr/0026-vocabulary-plan-requires-book.md)), and navigation to the homework page. This controlled replay is separate from the real PostgreSQL list/count and history-preservation tests, and does not claim real deployment acceptance. Stop the owned test database after backend checks. The linked-review browser suite (`node tests/frontend/vocabulary-linked-review.browser.cjs`) also exercises a resumed 50-word day across the new-to-review boundary. Set `VOCABULARY_SCREENSHOTS` to a directory when running these two browser suites to capture the daily total setting, Today actions and the first assigned review.

The same routine checks the photo import in mobile WebKit and desktop Chromium with a loopback API. It measures the dialog's own scroll width and control bounds during upload, recognition, corrections, confirmation and recovery. The narrowest preview is 320 px. Set `VOCABULARY_SCREENSHOTS` to save the rendered states.

### Listening calendar and server dates

After building the teacher frontend, run `node tests/frontend/teacher-listening.browser.cjs` with Playwright and Chromium. It serves the synthetic Daily fixture on loopback. The test covers the yesterday filter, keyboard date selection, a failed day and retry, long recording names, student navigation and focus on close at 390, 768 and 1280 pixels.

Run `node --test tests/frontend/listening-calendar.test.cjs tests/frontend/textbook-audio.test.cjs tests/frontend/vocabulary-checkins.test.cjs tests/frontend/vocabulary-learning.test.cjs` after student frontend npm ci. Shared calendar tests execute the actual Vue script/template for both portal paths, date detail, separate passes, history exclusion, errors and stale students. Meter tests cover native wrap, skipped short recordings, final unsampled progress at pause/hide/stop/track change/student switch/unmount, and the original student/visit ownership of closing loop passes. Build both frontends. Server PostgreSQL and BFF permissions remain separate required checks; see [Student calendar](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md).

## Vocabulary notebook

Run `npm ci && npm run build` in `src/user_portal/frontend` and
`src/teacher_portal/frontend`, then from the repository root run
`node --test tests/frontend/vocabulary-notebook.test.cjs`. It compiles the
shared `VocabularyNotebook.vue` with controlled HTTP and covers the student
and teacher routes, search, adding an existing meaning, submitting a new one,
removal rights, server error messages and late responses after switching
students ([ADR-0027](../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)).
In both modes it also covers rejected words: the 未通过 badge, the reason or
the generic line when there is none, the submission hint saying a rejected word
stays with the reason and can be changed and resubmitted, and that a rejected
word does not block adding the catalog meaning. Editing a rejected word is also
covered in both modes: the 修改并重新提交 button on every rejected word, the
prefilled inline form, the resubmit route and body, a failure that keeps the
form open with the server message, and a success that closes it and reloads.
Words revised during review are covered in both modes: the 审核时已修改 badge
only on items with `original`, the 原来填写 line with the entered word, part of
speech and meaning, the review note rendered as plain text, the generic
审核时修正了内容 line when there is no note, and the unchanged removal rule.

## Administration console client

From the repository root run `node --test tests/frontend/admin-console-session.test.cjs`. It executes the actual shared `utils/consoleSession.ts` with a controlled `fetch`: the session envelope, the sign-in URL, the one-time `authError` read, CSRF tokens on writes (refetched once when stale, never for other 403s) and both logout outcomes. It does not cover a real browser, cookies or SignaCore; see [AdminConsole.Shared](../../src/ruoyu.common/docs/bff-shared/AdminConsole.md#verification).

`node --test tests/frontend/admin-console-api.test.cjs` executes the shared `utils/consoleApi.ts` the console pages use for their JSON calls: the success envelope, server messages and error codes, a 401 marking the session expired, and the fixed messages for unreadable answers and network failures.

`node --test tests/frontend/admin-console-students.test.cjs tests/frontend/admin-console-teachers.test.cjs` executes the shared `utils/consoleLists.ts` (subject glyphs, relative days, the page window, subject order and phone grouping) and checks the student and teacher pages: search as you type, the subject chips and grid, the change list before saving subjects, the student access switch that confirms first, and the row actions' accessible names.

`node --test tests/frontend/admin-console-uploads.test.cjs` executes the User Portal console's `console/uploads.ts`: thumbnail and original image links, which images can be assigned, the per-group outcome messages and Beijing-time display.

`node --test tests/frontend/login-quote.test.cjs` executes the shared `utils/loginQuote.ts`: the anonymous no-store read of one random line, the default kept on any failure, and the line break after the first full-width comma.

Homework assignment attachment/edit/delete checks: `node --test tests/frontend/homework-assignment-attachments.test.cjs`. Covers draft retention, multiple uploads, permissions, submission/delete conflicts and stale responses.

## Empty states and avatars

`node --test tests/frontend/empty-state.test.cjs` renders the shared `EmptyState` with its icons, compact and plain looks, and checks which character an account avatar shows. Suites that mount or server-render a page compile the real component through `empty-state-fixture.cjs`, so they read the same words as the page.

## Dialog headers

Run `node --test tests/frontend/dialog-titles.test.cjs` with the student frontend dependencies installed to check native dialog header templates across both portals and shared components. It reports the source location of each heading missing the shared style.

After building both portals, run `node tests/frontend/dialog-headers.browser.cjs` with Playwright on `NODE_PATH`. The student login, teacher assignment and student administration fixtures check heading typography, close icon and hit-area dimensions, room for the title and dismissal at 390 px and 1440 px. Set `DIALOG_HEADER_SCREENSHOT_DIR` to capture each rendered header.

## Notebook photo and word-family dialogs

After building both portals, run `node tests/frontend/vocabulary-word-family.browser.cjs`
with Playwright on `NODE_PATH`, mobile WebKit at 375 px and desktop Chromium at 1440 px. Both portals check the photo dialog's rendered title, close target, touch opening and dismissal, keyboard focus on the file picker and return to the opener.
The student page and teacher drawer also use synthetic notebook and family responses to verify filter and source changes, selection retention, an unobstructed confirmation button, focus restoration and explicit
confirmation of a selected meaning, the source label on an existing item, and
adding selected inflections, including simultaneous past-tense and past-participle selections for `eased` and both source labels on one item.

Run `node tests/frontend/vocabulary-linked-review.browser.cjs` with the built User
Portal and the same Playwright runtime. It verifies all three linked question
types in daily and free review at 375 px, including the relation diagram, English labels before scoring, Chinese labels after scoring, keyboard input, answer reveal
and when target pronunciation is available. It also covers a continuous 50-word day,
focus after scoring, Tab staying inside the full-screen layer, a held Enter and long
words on one line at 375 px and 1280 px. At 390 px it checks that a repeated tap answers
nothing, that tapping on while the next question loads does not answer it, that steady quick tapping still
gets through, and that Back closes the layer. A long meaning and its four options must fit six small
window sizes without scrolling. At 1180 px
it simulates an on-screen keyboard over a fill question, whose prompt stays in sight, moves between the page's tabs with the arrow
keys, and leaves the session for the tutor. Failed reads and answers, refused answers, pronunciation and the summary
must keep the keyboard on the next step at 375 px and 1280 px; reduced motion and forced colors are emulated. Scenarios that click faster than a learner use
`alternate-clicks.cjs`, because the layer drops a second tap on the same spot.

## Exam reports

Build both portal frontends, then run `node --test tests/frontend/exam-report.browser.cjs tests/frontend/exam-archive.browser.cjs tests/frontend/teacher-exam-archive.browser.cjs` with the external Playwright runtime. The report fixture exercises keyboard and touch navigation, safe text and math rendering, draft conflicts, explicit publication, history, revocation and gallery state. Set `EXAM_REPORT_SCREENSHOTS` to a local output directory to capture synthetic reader states.

### Cross-repository acceptance

Use a sibling Emenda checkout containing [the synthetic fixture generator](https://github.com/philfanzhou/Emenda/pull/217). Build both portal frontends first and configure Playwright as above. From the Ruoyu root in PowerShell run the following with a fresh scratch directory. Keep the files outside source control.

```powershell
$env:EMENDA_PORTAL_FIXTURES = (New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))).FullName
$env:EXAM_REPORT_SCREENSHOTS = $env:EMENDA_PORTAL_FIXTURES
dotnet test ../Emenda/src/Tests/Emenda.Service.Tests -c Release --filter "FullyQualifiedName~PortalExamFixturesTests|FullyQualifiedName~ExamPdfTests"
if ($LASTEXITCODE) { throw "Synthetic generation failed" }
node --test tests/frontend/exam-archive.test.cjs tests/frontend/exam-archive-upload-swipe.test.cjs tests/frontend/exam-archive.browser.cjs tests/frontend/teacher-exam-archive.browser.cjs tests/frontend/exam-report.browser.cjs tests/frontend/portal-workspace.test.cjs tests/frontend/portal-workspace.browser.cjs  tests/frontend/exam-acceptance.browser.cjs
```

The acceptance test skips without the fixture directory. Require all twelve portal combinations and zero skips for sign-off. Authentication, BFF responses and export job transitions are local fixtures. The published document, original bytes and PDF come from Emenda. Reconcile within one run since identifiers and file digests vary. Verify signed calls, database behavior and real grants in the separate integration suites.

#### Reviewed baseline

Windows, Ruoyu 02a5a7a8d portal builds, Emenda 0351228, contract 1, skill 1.0.0, .NET SDK 10.0.403, Node 26.13.0 and Chromium 159.0.8154.6. Nine renderer tests and 49 portal checks passed. At 390 × 844 touch and 1280 × 880 desktop, both roles showed matching normalized report text and downloaded the same bytes after hiding annotations.

| Synthetic publication | Score and recovery | Originals / red marks / corrections | PDF pages |
| --- | --- | --- | --- |
| Physics | 88/100 + 13/18 = 101/118. Conditional 2 + 2 + 1 stays separate. | 14 / 169 / 10 | 16 |
| Chemistry | 36/45 + 22/55 = 58/100. Separate 22 lost from 6 conditional. | 8 + 2 answer cards / 120 / 7 | 12 |
| Long | 88/100, B and total pending, one unanswered, review complete | 60 / 180 / 0 | 68 |

- [x] Inspected learner phone and teacher desktop captures for score, navigation, recovery prose and math. No viewport overflow in the twelve cases.
- [x] Inspected PDF report openings, the last landscape answer card with red text and strokes, and the long table ending at row 180 with repeated headers and wrapped linear math. Rotation patterns exercise geometry only. Handwriting still needs pilot review.
- [x] The last corrupt original aborted rendering. Revocation at file fetch prevented a second download and cleared the teacher archive. Companion suites cover cancellation, retry, conflicting saves, pending review, missing reports and standard export with complete export unavailable.
