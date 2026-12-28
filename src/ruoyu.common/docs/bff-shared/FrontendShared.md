# 前端共享组件

路径：`src/ruoyu.common/frontend/shared/`

引用方：user_portal、teacher_portal


## Ink & Paper 设计系统（2026-10）

两个门户共用一套手写设计系统，入口在 `src/ruoyu.common/frontend/shared/styles/ink-paper.css`，每个 Portal 在 `main.ts` 中先引入该文件，再引入自己的 `styles/global.css`。共享文件提供纸/墨/朱砂色板、字体栈、旧 CSS 变量映射、全局 Toast/Spinner/弹层动画、行内读取失败提示 `.ip-alert`（`<p class="ip-alert" role="alert">message <button>重试</button></p>`: a tinted row with an alert icon and the retry pill at the line end）、读取中的文字行 `.ip-loading`（a small ring before the text; `.ip-loading--center` centres it）、未知数字 `.ip-unknown`（`<b class="ip-unknown">–</b>`）、骨架块 `.ip-bone`（sized with `--w` / `--h` / `--r`, tinted from the text colour）、服务器图片格子的加载/失败状态（`[data-image-state]`：加载中显示骨架微光，失败时隐藏破图并显示图标与「图片加载失败」，由 `utils/imageState.ts` 的 `v-image-state` 设置）、横向滚动筛选条的边缘渐隐（`[data-scroll-fade]`: only an edge that still hides chips fades out, set by `v-scroll-fade` from `utils/scrollFade.ts`）和通用页面容器；各 Portal 的 `global.css` 只覆盖角色主色与页面底色。管理端页面另外引入 `styles/console.css`（`cx-` 前缀的表格、表单、按钮和提示样式），面向学生和教职工的页面不加载它。

| 角色 | 主色 | `global.css` 覆盖 |
|------|------|-------------------|
| 学生 | 松烟绿 `#2f6350` | `--color-brand` 等 |
| 教师 | 靛青 `#3f5b79` | `--color-brand` 等 |

### Skins

Both portals and both administration consoles offer three visual schemes for the same pages. **纸墨** (paper) is the default and is the Ink & Paper design described above. **日知** (`rizhi`) is a 青绿山水 workspace. **明窗** (`mingchuang`, from 明窗净几) is a clean indigo workspace. Each is a different palette and a different page structure, not only different colours. No skin is a dark mode: light and dark are left to the browser and the operating system.

| | 纸墨 (paper) | 日知 (rizhi) | 明窗 (mingchuang) |
| --- | --- | --- | --- |
| Surfaces | Warm paper `#f3efe6`, cream cards | Rice paper `#f6f4ee` with a faint dot grain, white cards on longer soft shadows | Cool grey canvas `#f3f4f9` under a single indigo glow, white cards with soft shadows and no texture |
| Type | Serif display headings (`--font-display`), mono English labels | Serif display headings; English labels in the letter-spaced sans; a 青柠 `--rizhi-citrus` highlighter under key words | Sans throughout: `--font-display` and `--font-mono` point to `--font-sans`; bold titles, no letter-spacing, no English eyebrows |
| Shape and depth | Radii 8–22 px, hairline rules, faint shadows | Radii 10–24 px, softer rules, deeper shadows | Radii 10–22 px, light rules, soft layered shadows; tab rows become grey segmented tracks with a white thumb |
| Navigation | 274–286 px dark ink rail that can collapse to icons; console sidebar to match | One 84 px rice-paper rail with each label under its icon, a cinnabar 「若」 seal, a 4 px bar beside the current item, 「日知其所亡」 set vertically above the account; it never collapses. The console keeps its sidebar in the same palette and seal | A 236 px white sidebar with an indigo gradient 「若」 tile, the role name under the brand, the current item on a soft indigo wash and the account as a card at the foot; it never collapses. On a phone the student tab bar drops 我的 (four tabs) and the top-right avatar opens the account menu, whose 个人中心 leads to 我的; the avatar is ringed while 我的 is open. The console sidebar turns white with the same tile |
| Page heading | A 26 px serif page name, then a short rule and the English label (`.page-overline`) | A journal heading (`RizhiPageHead`): rule and English eyebrow, a large serif title and the day's date; on a phone it sits on a small landscape band, which `compact` reduces to the title on short phones (the student 日常 page). Pages without one show `.page-overline` restyled the same way | The page title and a one-line hint (`PortalTab.hint`) sit in a white top bar from 1024 px, with the student switch as an indigo pill at the right; below 1024 px a bold `.page-overline` title |
| Page structure | One column | 日常 (student): a 青绿山水 hero for today's task with a progress ring, check-ins beside 单元突击, and from 1280 px a context column (`RizhiDailyAside`: student, a 论语 verse, 待办作业). 日常 (teacher): student cards at every width instead of the table, cards needing attention topped with a cinnabar or amber bar, and from 1280 px yesterday's summary as a 黛蓝 landscape card in a right column. 我的: the identity banner on a landscape | 作业 (student): cards in two columns from 900 px. 收录: a centred upload card with a gradient tile. 日常 (student): 单元突击 as an indigo gradient card. 日常 (teacher): yesterday's count and the week's bars on a full-width indigo banner, the three filtering numbers as separate cards |
| Role colour | Student jade `#2f6350`, staff slate blue `#3f5b79` | Student 石青 `#2f6f87`, staff 黛蓝 `#2e4a6b` | Indigo `#4f46e5` for both roles |

- **Storage.** The choice is a browser preference. It is stored in `localStorage` under `portalSkin` (`rizhi` or `mingchuang`). The default paper skin is stored as no entry, and any other value, including the retired `sky`, `night` and `system`, reads as paper. Both portals and their consoles share the entry when they are served from the same origin. No server, account or database stores the skin, so another browser or device starts on paper. When storage is blocked, the chosen skin still applies to the open page.
- **Mechanism.** A non-paper skin is `<html data-skin="rizhi">` or `<html data-skin="mingchuang">`; paper has no attribute. 明窗 follows the same pattern as 日知 below, with a `:root[data-skin="mingchuang"]` token block, its own `--mingchuang-*` details and rules scoped under that attribute; rules that only follow the role colour are shared as `:root:is([data-skin="rizhi"], [data-skin="mingchuang"])`. Its markup differs only in `PortalShell` (the top-bar title and the phone tab bar), behind `v-if` on the skin. The 日知 skin is `<html data-skin="rizhi">`. `ink-paper.css` declares a `:root[data-skin="rizhi"]` block that overrides colour, radius and shadow tokens and adds the `--rizhi-*` details. Each portal's `global.css` sets its 日知 role colour in its own block. Rules that are more than a token are scoped under `:root[data-skin="rizhi"]`: the page background and headings at the end of `ink-paper.css`, the console page head in `console.css`, the top bar, tab bar, rail and sidebar in `PortalShell.vue` and `ConsoleShell.vue`, and the page layouts in the components that own them. Markup that exists only in 日知 (`RizhiPageHead`, `RizhiDailyAside`, the `RizhiLandscape` scenes, the rail verse) is rendered behind `v-if` on `usePortalSkin().skin`, so paper keeps its DOM. Both skins read the same data and offer the same actions; the 日知 aside reads only what the portal already offers (the current student and the 待提交 homework of the last two weeks). In a scoped `<style>`, write `:root[data-skin="rizhi"] .x`, never `:global(:root[data-skin="rizhi"]) .x`: Vue makes the whole selector global and the rule lands on `<html>`.
- **Landscape.** `RizhiLandscape.vue` draws the 青绿山水 scene (layered ridges, mist bands and a sun) from fixed parameters as an `aria-hidden` SVG that fills its positioned parent; `tone` is `qing` (student) or `dai` (teacher). It is decoration only.
- **Before first paint.** Each HTML entry has the same inline `<head>` script, `skinBootScript` in `utils/portalSkin.ts`. It sets the attribute and the `theme-color` meta before the stylesheets paint, so a 日知 or 明窗 reader never sees a paper flash. `main.ts` then calls `usePortalSkin()`, which applies a choice made in another tab of either portal.
- **Choosing.** The 我的 page has a 外观 group with three choices, each shown as a miniature of its layout (rail, heading and card). The account menu has the same choices as a compact segmented row. Both use `SkinPicker`. A console has room for one palette button beside sign-out, which steps through the skins in picker order (纸墨 → 日知 → 明窗 → 纸墨) and names the next one.
- **Tokens a skin relies on.** `--color-on-brand` is text on a filled brand surface. `--color-on-accent` is text on a seal or red fill. Tokens whose name starts with `--rail-` paint the desktop rail and console sidebar: `--rail-bg-from` and `--rail-bg-to` are its background, `--rail-ink-rgb` and `--rail-wash-rgb` are space-separated RGB triples for its translucent ink and hover washes, `--rail-edge` is its border, and `--rail-badge-ring` rings a count badge on the collapsed rail. Inside the rail `--paper` and `--paper-high` point to `--rail-paper` and `--rail-paper-high`, the rail's own ink. `--color-brand-deep` is the brand on those surfaces and in gradients. `--color-feature-surface` and `--color-on-feature` are the textbook audio deck. `--tint-brand`, `--tint-brand-strong` and `--tint-brand-border` are light role-colour tints (AI tutor reading tint; in 日知 also the vocabulary unit sprint card). `--highlight-inset` is the 1 px top highlight on slips. `--color-accent-plum` (chemistry) and `--color-accent-violet` (politics), each with `-bg` and `-border` variants, replace fixed subject-pill colours. Paper must look the same as before skins existed: a token's paper value is the literal it replaced. Where one token cannot match every literal it would replace, the component keeps its paper literal and changes only under a non-paper skin (the update notice, the summary banner over extraction results, the AI tutor mark end via `--tutor-mark-end`, the vocabulary tint via `--vocab-tint`). `portal-skin.test.cjs` checks these paper values.
- **Regression.** `node --test tests/frontend/portal-skin.test.cjs` checks the skin rules and the boot script against the module and its placement in all four HTML entries. It also checks that 日知 and 明窗 each change colour, radii, shadows, the rail and the page structure rather than only colour, that the rail and sidebar draw every colour from rail tokens, that scoped skin rules avoid `:global()`, and the three places to choose a skin.

### Dialog headers

Student, teacher and administration dialogs use the shared `.dialog-title` style for window headings. It uses the display family of the page headings (serif in 纸墨 and 日知, bold sans in 明窗) at weight 600, 17 px at the default root font size and 18 px from 960 px wide, in full ink. Use the heading element appropriate to the dialog. A long title can wrap beside the close control. A drawer opened for one assignment is named after it: the header holds the assignment's own title with its tags underneath, in both portals, and the generic name (作业详情, 打卡详情) shows only while loading or when no title is available.

Use `CloseButton` for a dismiss icon. Its 16 px glyph sits inside a 44 × 44 px button. Use `variant="quiet"` in a header row, give the button a contextual accessible name and bind the dialog's saving lock where applicable. The shared style supplies hover, keyboard focus and disabled states. Dark image tools set `--dialog-close-color` for contrast. The photo viewer also sets `--dialog-close-backdrop` so the white glyph stays visible over light images. Confirmation dialogs keep their existing Cancel action.

The student and teacher `PortalShell` tracks the last input across the page and its dialogs. Touch and pen activation keep DOM focus on the active control without drawing a keyboard ring. The next keypress restores keyboard focus indicators, including on phones. For a file input overlaid on a visible label, apply `.file-picker` to the label so keyboard users can see its focus. Before calling `showModal()` from a button, focus the opener so Safari can return focus to it when the dialog closes.

### Disclosures

A `<details>` summary in the student or teacher portal never shows the browser's ▸ triangle. Give it the `ip-disclosure` class: 13px semibold words followed by a chevron that points down while folded and turns up when open, with a 44px target no wider than the words. Add `ip-disclosure--row` when the summary is a whole row, which moves the chevron to the line end. A button with `aria-expanded` puts `<span class="ip-chevron" aria-hidden="true">` after its words for the same chevron. A summary that needs its own layout hides the triangle with `list-style: none` and `::-webkit-details-marker { display: none; }` and draws its own arrow: the notebook's 查看生词本 row puts the same arrow at the line end, like each saved word's row. `tests/frontend/disclosure-arrows.test.cjs` checks every portal component that renders a summary.

### 布局组件（`components/layout/`）

| 组件 | props / emits | 用途 |
|------|---------------|------|
| `PortalShell.vue` | props：角色/账号、`accountId`、`authToken`、导航与学生上下文（`tabs[].badge?` 为可选待办数，大于 0 时在 rail 与底部导航显示红色角标，超过 99 显示 99+）；emits：`select`、`students`、`logout` | 响应式应用壳；顶栏头像和 rail 账号打开共享账号菜单。未登录时隐藏导航与账号入口。 |
| `PortalAccountMenu.vue` | props：`role`、`userName`、`account`、`accountId`、`authToken`、`anchor`；emits：`close`、`profile`、`logout` | 账号、按权限过滤的站点入口、外观（compact `SkinPicker`, see [Skins](#skins)）、个人中心与本站退出；桌面锚定弹出，手机底部面板。 |
| `ProfilePanel.vue` | 账号、关联学生、科目、当前学生、是否有教师入口；optional `guideUrl` adds a “使用指南” row that opens in a new tab；emits：`open-students`、`select-student`、`change-password`、`logout` | “我的”页的账号与关联学生面板；只使用认证返回的数据，不新增接口。When the panel is at least 820px wide, an identity banner (the current student's name, grade and a switch action) sits above linked students and a narrower account column; narrower panels stack identity, students, then account. The linked-student count stays beside that section's heading, permission ownership is explained once below the list, and sign-out is a quiet secondary action. The identity area shows the role once and keeps the student picker beside the active student's name. A list of more than four students starts with a four-person preview. If the active student falls outside the first four, they occupy the fourth slot. 展开全部 restores the full roster in its original order and 收起 returns to the preview. The heading always gives the full count. Clicking anywhere on a non-current student card still selects that student without changing the default. The account column ends with the 外观 skin choice (`SkinPicker`, see [Skins](#skins)) above sign-out. |
| `LoginLanding.vue` | `overline`, `title`, `description`, `buttonText`, `restoring`. Emits `login`. | The signed-out page shows the portal role on every screen. A local landscape illustration sits beside the quote on wide screens and below the sign-in action in portrait. Long quotes wrap and the page can scroll. The button opens `LoginDialog`. While restoring a session it is disabled and reads 正在恢复登录…. |
| `AccountSearch.vue`（`components/console/`） | `api`、`excludeIds`、`busyId?`、`searchPath?`；`pick` 事件 | 管理端 SignaCore 账户搜索框；类型与 `accountLabel` 在 `utils/consoleAccounts.ts` |
| `LoginQuotesPanel.vue`（`components/console/`） | `api`、`landing`、`readers?` | 管理端“激励语”标签页：登录页实时预览、批量添加、AI 候选、搜索筛选、启停与删除；内部使用 `LoginPreview.vue` 和 `QuoteComposer.vue`；见 [LoginQuotes](./LoginQuotes.md) |
| `ConsolePager.vue`（`components/console/`） | `page`、`pageSize`、`shown`、`total`、`unit`、`disabled?`；`go` 事件 | 管理端列表底部的编号分页：“第 21–40 名，共 57 名”与页码按钮 |
| `ConsoleToast.vue`（`components/console/`） | `v-model`（提示文字） | 管理端页面底部的短暂确认提示，数秒后自动消失 |
| `SubjectPicker.vue`（`components/console/`） | `v-model`、`options`、`label`、`baseline?`、`disabled?`、`addedLabel?`、`removedLabel?` | 管理端学科九宫格（全选/清空）；给出 `baseline` 时列出保存将增减的学科，默认写作“新开放 / 将关闭”，教师管理写作“新增 / 不再负责” |
| `ConsoleDialog.vue` | `open`、`title`、`width?`、`locked?`、`flush?`；默认 slot、`footer` slot 与 `tools` slot；`close` 事件 | 管理端对话框：遮罩点击与 Esc 关闭，`locked` 时保存中不可关闭；打开与关闭带淡入/上移过渡（减少动态效果时关闭），640px 以下改为底部弹出、按钮等宽。`flush` removes the body padding so the content reaches the edges and scrolls its own parts; `tools` adds controls before the close button. |
| `ConsoleShell.vue` | `portalName`、`landingPath`、`apiBase?`、`sections?`（`ConsoleSection`：`id`、`label`、`icon?`、`hint?`）；默认 slot 收到 `fetch`、`expire`、`section` | Portal 管理端页面外壳（ADR-0030）：1024px 起为深色侧栏导航（品牌、门户标识、`sections` 导航、管理员与退出），以下为顶栏加横向导航；当前区块记在 URL hash。未登录、过期与错误时显示登录卡片（宽屏左侧列出各区块的 `hint`）；状态与请求见 [AdminConsole.Shared](./AdminConsole.md#frontend)。A palette button beside sign-out steps through the 纸墨, 日知 and 明窗 [skins](#skins). |

### 导航与断点

- Students see 答疑 / 收录 / 作业 / 日常 / 我的. Teachers see 错题 / 作业 / 日常 / 我的, with 日常 available for confirmed English teachers. The open book identifies 收录 and 错题. The checked clipboard identifies 作业 on both the rail and the bottom bar.
- `>= 1024px`：左侧 rail 固定，主内容独立滚动；更窄为顶栏 + 底部一级导航，主内容 `.portal-view` 独立滚动并保留安全区。
- Signed in, `.portal-view` keeps its scrollbar lane on short pages too (`scrollbar-gutter: stable`), so the page column does not shift sideways when switching between short and long pages on systems whose scrollbars take up space. The top bar measures that lane and moves the account entry and the desktop underline in by the same width, so they end where the page column ends. Where scrollbars overlay the content the lane is 0; the signed-out landing keeps no lane.
- The top bar and the page share one side margin, `--portal-gutter` on `.portal-shell`: 12px below 375px, 16px on phones, 22px from 480px, 34px from 1024px and 44px from 1280px. The brand or student switch, the page heading and the cards therefore start on one line at every width. On a window wider than the page column, the top bar insets its content with `--portal-inset` to the centred `--portal-column` (1120px, the `.ip-page` width), so both ends still line up. A page with another width sets `--portal-column` on `.portal-shell` through `:has()`: the wide 日知 pages (1280px and 1320px) and the tutor with its history docked at the edge (full width). A full-bleed band inside the page (the 日知 `RizhiPageHead` on a phone) uses the same variable for its negative margin.
- The page area keeps its top padding in `--portal-pad-top` (18px; 28px on desktop, 18px when the window is 700px high or less; 8px on desktop 日知). A sticky element offsets by that padding, so one that should sit directly under the top bar uses `top: calc(-1 * var(--portal-pad-top, 0px))`.
- In the top bar the teacher's name and subjects use the same type as the student switch beside them: the name in bold sans (14px, 15px from 1024px, 700 under 明窗) over one small line, so the two identities read as a pair.
- The rail can collapse into a narrow icon-only column (76px). The toggle sits beside the brand, labelled 收起侧栏 / 展开侧栏 with `aria-expanded`. Collapsed, the brand, site name, account name and signature are hidden. Each navigation label becomes a tooltip on hover and keyboard focus, and stays the button's accessible name. Pending badges move to the icon's corner. The account menu opens beside the avatar. The choice is stored per browser in `localStorage` under `portalRailCollapsed` (shared by both portals, see `useRailCollapse`); it starts expanded and does not affect widths under 1024px. The toast centring follows the rail width.
- The bottom navigation marks the active tab with a tinted pill behind its icon. The pending badge sits on the pill's top-right corner. The rail shows the current site as a label above the navigation, not as a boxed field.
- 品牌名在任何宽度都完整显示为“若愚智库”：桌面 rail 与窄屏顶栏一致，窄屏空间不足时由学生姓名省略让位，不缩写品牌。
- The top bar student switch shows the selected student's grade under the name, or 年级未设置 when the student has no grade, as the 我的 page does. 选择学生后开始 appears only while no student is selected.
- At 600px and below with the student switch visible, the teacher account entry keeps its avatar and menu affordance while the name and subjects move to the account menu, leaving room for the selected student. Pages without the switch retain the full account identity, and the accessible account label remains complete.
- 顶栏头像与 rail 账号按钮打开同一个账号菜单；“个人中心”进入“我的”，“退出登录”调用当前门户原有退出方法。“我的”页的改密、退出继续保留。

### 账号菜单与站点权限

两端均使用 `PortalAccountMenu`。顶栏账号入口只保留头像、当前站点文字与下拉箭头，沿用学生切换入口的轻量样式；默认、悬停和展开时均无外框、底色或阴影，保留至少 44px 的触摸高度和键盘焦点提示。桌面菜单位于该按钮下方或 rail 账号上方，低于 1024px 使用底部面板。支持关闭按钮、点击外部、Escape、键盘焦点循环与关闭后返回触发按钮；打开时背景应用设为 inert，并复用本站模态计数器锁定滚动。导航、退出或账号/token 变化关闭菜单；尺寸变化重新定位，触发按钮隐藏时关闭。手机支持底部安全区与短屏内滚动。

At 600px and below, when the top bar also holds the student switch, the account entry in both portals shows only the avatar and the arrow, so the selected student's name gets that room. The student avatar shows 学. The teacher avatar shows the first letter of the account name, or 教 when the name opens with a digit or symbol, such as a masked phone number (`utils/nameInitial.ts`).

User Portal 是学生站点：顶栏、侧栏和菜单统一显示“学生”，内部站点键为 `student`（`PortalRole` / `PortalShell` 的 `role`）；`parent` 不再使用，留给今后可能单独提供的家长站点。

Both menus provide profile and sign-out. A single-site menu shows the site beside the account name and keeps teaching subjects under the teacher's name. The switcher appears only when Student Portal `/api/auth/me` confirms the same account, teacher membership, the explicit student portal grant and at least one mapped learner. The site list marks the current portal. Choosing the other portal opens a confirmation dialog. Its optional checkbox makes the destination the account’s default site in this browser after a successful switch. Leaving it unchecked switches once. The destination rechecks access during SSO. The [portal authentication contract](./PortalAuthBff.md) describes handoff and revocation.

Run `portal-account-menu.browser.cjs` for menu layout, keyboard access and sign-out, and `teacher-only-login.browser.cjs` for teacher landing and recovery.

### 学生选择器

Both portals pass the selector's open state to `PortalShell` through `studentMenuOpen`. The top bar distinguishes the selected student’s tinted avatar from the solid account avatar. Below 360px the student name takes the place of its avatar. The menu arrows turn up when expanded. The student button exposes the same state through `aria-expanded` and points to the open dialog with `aria-controls`.

In `data/StudentSelector.vue`, 当前 marks the active student, the star marks the default and the check shows the candidate. Names and school details wrap. The footer keeps the candidate's name and available grade or school visible when the list scrolls. The profile also supports immediate switching without changing the default. Focus stays on the chosen profile card and the latest switch replaces earlier feedback. When both name and grade match, the list, confirmation, profile, notification and top bar include a distinguishing ID suffix (four to eight characters). If that would reveal the full ID or still collide, use a deterministic ordinal within that group. The suffix is for verification, never for selecting a record. In very short viewports the list takes priority. The summary remains visible for a pending change among multiple matches and is always available to assistive technology.

With more than five students, search filters names locally, highlights matches and reports the count. If the roster shrinks during a search, the field stays until dismissal unless the roster empties. A hidden choice cannot be confirmed or saved. Clearing the query restores the choice. 查看全部学生 returns focus to the field. After resizing, the focused row takes priority over the selection when scrolling it into view. An empty roster can mean either no linked accounts or a temporary lookup failure. Clear unavailable choices without claiming a student was unlinked. 如何关联 offers a page reload and guidance for checking account links.

A row previews a choice. 确认选择 switches without changing the default. 设为默认并切换 saves the choice before switching. For an active non-default student the save action reads 设为默认. No write is offered for the existing default. The portal waits up to ten seconds for a successful response before updating the roster. While waiting, the dialog prevents duplicate writes, selection changes and dismissal. Failure keeps the query and candidate available for retry or a switch without saving. Success is announced through the shared toast and updates the portal's cached roster. When a teacher acts before session restoration completes, the fresh roster retains the new selection and any confirmed default only for the same account and still-linked students. An untouched dialog follows the refreshed current student. A pending save tracks its submitted ID across name changes and reports a removed link. If a refreshed roster already confirms the requested default, the dialog can finish without a redundant retry. When an active choice loses its link after confirmation, the teacher sees a warning naming the new current student if available. Stale announcements are dismissed when identity details change. The ten-second deadline includes waiting for token renewal. Expiration clears the student context and closes the dialog. A forced close discards the pending UI action so a late response cannot lock or confirm a later dialog.

At 1024px and wider the dialog opens below the top bar trigger or in the centre from other entry points. Narrow screens use a bottom sheet. Opening resets the query and reveals the current student. Tab stays in the dialog. Down from search enters the list, arrows and Home/End move focus, and Space or Enter selects the focused row. Outside click, close and Escape restore focus to the opener.

After building both portals run `node tests/frontend/student-selector.browser.cjs` with Playwright available through `NODE_PATH`. It covers positioning, search, same-name students, keyboard navigation, profile switching, pending writes and recovery in both portals.

### 共享样式边界

- 保留旧变量名（`--color-surface`、`--color-brand`、`--radius-*`、`--shadow-*`）供既有组件直接使用，减少组件级改造。
- 新增共享类：`.ip-page`、`.ip-page--narrow`、`.ip-panel`、`.ip-overline`、`.ip-serif`。
- `.page-overline` is the heading of each primary page and lives in `ink-paper.css`: the page name in an `h1.cn` (26px serif, 23px on a phone, 22px on a desktop window 700px high or less), a short brand rule and the 10.5px mono English label. It is flush with the cards below and larger than any section title. `.page-overline-row` puts the page's one action or section switch at the end of the same line (新建任务, the 收录 switch) and lets it drop below on a phone. Pages do not redefine either.
- Section headings inside a page use `.ip-section-head` on the row and `.ip-section-title` on the heading: a 3 px brand tick, the title in the 20px serif and a hairline under the row. A count, filter pills or a picker may share the row and wrap below the title on a phone. 明窗 drops the tick and the hairline and sets the title in bold 16px sans. Used by 上传记录 and 错题本 (student), 已存试卷 (both portals) and the teacher's per-subject mistake heading.
- One group inside a list, and one part of a dialog or detail view, is headed by `.ip-group-title`: the name in the 15.5px serif, an optional `.ip-group-count` and a hairline to the edge. `data-tone` (`yellow`, `blue`, `green`) adds a status dot. Used by the homework status groups, the exam months and the report terms in both portals, and by the parts of the homework details (作业要求, 附件, 我的提交), the teacher review and progress dialogs, a report (主要发现, 本版资料) and the 听课文 picker. Rows under a status heading do not draw the same status again; they keep the word for screen readers.
- `.ip-tabs` with `v-glide="'line'"` is the row of status tabs above a list: underline tabs with an `.ip-tab-count` each, equal widths on a phone, a grey track under 明窗. Both homework pages use it. `data-tone` colours the count that waits on this side.
- Text colours reach a 4.5:1 contrast on every surface tone of their skin, including the quietest one (`--color-text-muted`), and each accent does on its own `-bg` tint. `portal-skin.test.cjs` checks the tokens.
- Subject colours have one source, the `[data-subject]` rules in `ink-paper.css`. An element that names a subject sets `:data-subject="getSubjectClass(name)"` and paints with `--subject-ink`, `--subject-tint` and `--subject-line`, each with a neutral fallback for an unknown subject. Components never map a subject to a colour themselves. 数学 blue, 语文 amber, 英语 green, 物理 orange, 化学 plum, 生物 olive, 历史 red, 地理 teal, 政治 violet; each skin supplies its own shade, and `--subject-ink` keeps at least 4.5:1 contrast on `--subject-tint` in every skin. `.ip-subject` is the small label. Used by homework rows and details, record and mistake cards, the re-practice book and rows, 考试档案, 学情分析, the worksheet review cards and the 日知 homework aside.
- `.ip-tag` is the one small label for a state, a kind or a grading method: 20px high, 6px corners, 11.5px semibold, a hairline in its own colour and no dot. `data-tone` takes `brand`, `green`, `blue`, `yellow`, `orange` or `red`; without it the tag is neutral. A subject uses `.ip-subject`, which has the same measurements. Rounded pills are for controls and counts, never for labels.
- `.ip-back` is every way back to a list (返回试卷列表, 返回列表, 返回上传记录, 返回已学词, the back button of the practice dialogs and 单元突击, 取消编辑). The class draws the arrow, so the button holds only its words. The target is 44px high.
- An open exam paper or report takes the whole page: `CollectionHeader` hides the 收录 heading and its switch, and the bar with `.ip-back` sits flush at the top, in both portals.
- A row title (homework, re-practice task, exam) keeps to one line on a wide screen and takes up to two on a phone before it ends in an ellipsis.
- The primary button of a page or form uses `--radius-md`, like the buttons beside it. Full pills are for filters, switches and small actions inside a row or a card (去提交, 筛选).
- The `.ip-alert` of a failed read on a page, in a list or in a record's detail offers the same word, 重试; the re-practice dialogs, where a read can drop unsaved edits, say 重新读取. Where a page can show several, the button's `aria-label` says what it reads again (重试目录, 重试易错词).
- `.ip-note` is a quoted or summarised passage: a flat tint with 12px corners, coloured by `data-tone`. It has no bar down its side. A selected card or row is marked by a full ring or a tint, also without a side bar.
- Text fields share `--field-bg`, `--field-line` and `--field-ring` for the surface, the border and the focus ring, with `--radius-md` corners. A component sets only its size and padding.
- `.ip-facts` is one line of short facts with a thin dot between neighbours. A fact that starts a wrapped line shows no dot, and `.ip-facts-tail` keeps the last facts together when they wrap. `--facts-gap` sets the spacing. Used by exam rows and details, analysis reports, re-practice rows and the re-practice record on mistake cards.
- `.ip-chips` / `.ip-chip` are the subject filter pills on 收录, 作业, 考试档案 and 学情分析: 34px high (36px on touch), 13px text, filled with the brand colour when `aria-pressed="true"`.
- `.ip-pick` is the same pill for choosing several options: `<label class="ip-pick"><input type="checkbox">初二</label>`. The real checkbox lies invisibly over the whole label, so it keeps its name, focus and keyboard use. Used by the mistake filter panel and the recommendation panel.
- `.ip-segment` with `v-glide` is a 36px segmented switch for two to four short choices. Used by `PracticeTypeSwitch`, the homework type switch, and by the 整卷计分 / A、B 卷 switch in the exam form. Every segmented switch has this look: a recessed rounded track with a raised paper thumb and brand-coloured text. A solid brand fill is for primary buttons and filter pills, not for switches. The 待组卷 subject row (`.rp-switch`) can hold more subjects, so on a phone it scrolls sideways with `v-scroll-fade` and keeps the open subject in sight instead of wrapping.
- Figures (counts, page numbers, dates in a calendar, progress) use the sans family with `font-variant-numeric: tabular-nums`, or the display family where a number is the headline. `--font-mono` is only for the English eyebrow labels and technical values in the consoles.
- Checkboxes are drawn by `ink-paper.css`: an 18px paper square that fills with the brand and shows a white check, or a bar when indeterminate. A component may set its own size. A checkbox drawn as a switch adds `data-switch` and draws itself. Forced-colors mode keeps the native control.
- Field text size: `input`, `textarea` and `select` default to 16px. A component may set a smaller size, and that size applies with a mouse and keyboard. On touch screens (`hover: none` or `pointer: coarse`) the shared file forces 16px so that Mobile Safari does not zoom into a focused field.
- Date fields keep the native picker. `ink-paper.css` gives every `input[type="date"]` tabular digits, muted separators, a softly tinted focused segment, and a calendar icon in the muted ink color. Add `:data-empty="!value || undefined"` to an optional date so its empty 日/月/年 hint is muted like a placeholder.
- Drop-down fields keep the native option list. Give a `<select>` the `ip-select` class to replace the browser's black arrow with a thin chevron in the muted ink color. The chevron sits 12 px from the edge, and the field reserves space for it. The class wins over a component's scoped field rule but sets only the arrow, its spacing and the cursor, so the component keeps its own colors and borders. A select on a dark surface sets `--ip-select-chevron`, and a borderless one sets `--ip-select-inset: 0px`. Selects that already draw their own chevron (the catalog filters, the 听课文 speed, the scope-book filters, the report version picker and the admin `.cx-select`) keep it. `tests/frontend/glide-and-select.test.cjs` checks every portal select.
- Segmented switches and tab rows move one marker to the chosen item instead of switching each item's background or underline on and off. Add `v-glide` (a raised thumb behind the item) or `v-glide="'line'"` (a 2 px underline on the row's bottom rule) from `@shared/utils/glide` to the row whose direct children carry `aria-pressed` or `aria-selected`. The marker appears in place on first paint, slides on later changes, fades out while nothing is chosen and stays still under reduced motion. A row colors it with `--glide-bg`, `--glide-shadow` and `--glide-radius`. Under `[data-glide]` the row hides the item's own active background or underline, so the static look still applies before the directive runs. On a dark marker, the label's color transition uses `--glide-duration` so that it changes with the slide. Used by the 收录 switch, the login method switch, student 作业 status tabs and date shortcuts, student 日常 vocabulary tabs, teacher 日常 module tabs and roster filters, teacher 作业 status filter, and the teacher task drawer's segmented bars.
- `EmptyState` is the one look for a list with nothing in it: a dashed slip with an icon disc tinted with the role color, a serif title without a full stop, a muted description that says what will appear or what to try, and an optional action. `compact` turns it into one row for a small section with other content below it (上传记录, 易错词义, import tasks). `plain` drops the dashed slip for a list that already sits inside a card (the 日常 roster). Do not write a bare “暂无…” line for an empty list. A read still in progress uses `.ip-loading` or a skeleton, and a failed one uses `.ip-alert`; neither shows an empty state. The shared file adds no overrides to it.
- 状态色映射到纸感低饱和色；页面上不引入通知、统计或未实现能力。

## 共享组件清单

### common/（S 级，字节级相同，零风险抽取）

| 组件 | 路径 | 用途 |
|------|------|------|
| `CloseButton.vue` | `common/CloseButton.vue` | 通用关闭按钮（× 图标） |
| `PasswordField.vue` | `common/PasswordField.vue` | Shared masked password input with an in-field, labelled show/hide action. Keeps the caller's `id`, `autocomplete`, `v-model`, placeholder, disabled state and native form attributes. The action is `type="button"`, supports pointer and keyboard activation, and does not submit the form. Clearing the value, disabling the field or changing its `id` restores masking; reveal state exists only in component memory and no password is persisted or logged. The field owns its full visual style, including the 48px frame, portal-brand focus ring and a 40px desktop / 44px touch toggle. |
| `ConfirmDialog.vue` | `common/ConfirmDialog.vue` | 通用确认对话框（含遮罩、标题、消息、确认/取消） |
| `ToastDisplay.vue` | `common/ToastDisplay.vue` | Global toast. It appears under the top bar, centred over the content column (beside the desktop navigation rail). Each type (success/warning/info) has its own solid icon badge. A persistent `role="status"` region announces every message to screen readers, including a repeated one. Hovering holds the toast, and a click dismisses it. |
| `SkeletonCard.vue` | `common/SkeletonCard.vue` | Loading placeholder that mirrors the cards it replaces: `variant="record"` (default, thumbnail and text rows for mistake lists) or `variant="homework-rows"` (status group header and one grouped surface of list rows, used by the student homework list and the teacher homework board). Exposes `role="status"`; the shimmer stops under reduced motion. |
| `SkinPicker.vue` | `common/SkinPicker.vue` | The [skin](#skins) choice as a radio group (`<fieldset>`, native radios, legend `外观`). The default layout shows three cards on the 我的 page, each with a miniature of its skin. `compact` gives a segmented row for menus. Give a second picker on the same page a different `name`. Choosing a skin applies it at once through `usePortalSkin`. |
| `ListPagination.vue` | `common/ListPagination.vue` | Shared numbered pagination for both mistake archives, the re-practice mistake book (`PracticeBook`) and the student homework list. Props are `currentPage`, `totalPages`, optional `totalCount`, `countUnit` and `label`; `change` emits only a different valid page. Labelled previous/next buttons, `aria-current="page"`, visible keyboard focus and 40px targets are consistent on both portals. Five numbered pages appear on larger screens and three on phones, with current/total context alongside or below the controls. |

### common/（A 级，props 化文案差异）

| 组件 | 路径 | props | 用途 |
|------|------|-------|------|
| `LoginDialog.vue` | `common/LoginDialog.vue` | `role?: 'student' \| 'teacher'`（默认 `'student'`） | 登录对话框；内部根据 role 计算文案映射表（标题/副标题/提示/按钮/页脚） |

#### Confirmation focus and pending actions

Both portals use `ConfirmDialog` for destructive actions. It shows a warning icon
by default. Site switching uses `icon="switch"` and the portal's primary color.
The entire preference row toggles the checkbox. It starts unchecked and only
saves the selected site for this account and browser when the user confirms.

Long descriptions wrap and scroll within the viewport while the action row stays
visible. The transition and loading spinner respect reduced motion preferences.
With `managedFocus`, the dialog exposes its title and description to assistive
technology. Focus starts on the first available control, usually Cancel. Tab and
Shift+Tab stay inside the dialog. Escape requests cancellation without closing an
underlying drawer. Focus returns to the opener if it is still mounted.

Teacher assignment deletion, Daily revocation and student record or photo
deletion use both pending flags. During the request, `cancelDisabled` blocks
Cancel, backdrop clicks and Escape. `confirmDisabled` shows progress and prevents
duplicate submissions. Neither action emits events during the exit transition.

#### LoginDialog 设计说明

- The sign-in dialog shows the entry-specific hint below the submit button. Passwords start masked. The eye button toggles visibility without editing the value. Changing methods, submitting a valid form or closing the dialog masks it again.
- The dialog passes its title as `dialogLabel` to `BaseDrawer`. This opts into an accessible modal name, Tab and Shift+Tab containment and focus return to the opener if it is still mounted. With a fine pointer the account field gets initial focus. On touch screens the drawer itself gets focus to keep the keyboard closed.
- In drawers with a dialog label, keyboard navigation includes native disclosure summaries and skips controls inside collapsed details.
- **BaseDrawer 依赖**：BaseDrawer 已抽取为 B 级共享组件（`@shared/components/data/BaseDrawer.vue`）。共享 LoginDialog 通过 `@shared/components/data/BaseDrawer.vue` 引用，不再依赖各 Portal 本地副本。
- **useAuth 差异**：两端 `useAuth()` 签名不同——仅 user_portal 返回 `pendingAction`（`Ref<PendingAction | null>`，`PendingAction = 'view-list' | 'upload' | null`）。共享组件仅在 `role === 'student'` 时读取 `pendingAction` 驱动动态副标题/提示文案；teacher 使用 roleConfig 静态文案。通过 `as unknown as` 安全访问可选属性，避免 teacher 构建时的 TS 类型错误。
- **Discovery and paths**: every open creates a new in-memory dialog generation and makes a fresh `GET api/auth/login-options` with `cache:'no-store'`. The existing `BASE_URL` resolution produces `/api/...` for User and `./api/...` for staff under `/teacher/`. Only HTTP200 and exactly the two boolean fields `passwordEnabled`/`smsLoginEnabled` are accepted. Loading, disabled, missing or malformed discovery and transport failures retain usable password login and omit the SMS switch, fields, send button and SMS explanation. Reopening retries; no capability cache or storage key is added. `passwordEnabled` does not establish a new password authorization policy.
- **Methods and credentials**: password is the default on each open. Enabled SMS makes deliberate switching available; a discovery reply never switches the form, changes the password or cancels pending password login. Shared `types/auth.ts` defines password/SMS credentials and options. `utils/login.ts` preserves exact password input, routes only to this Portal, validates complete successful login and checks caller cancellation after fetch/JSON. Each Portal retains its single token/user/student/subject initialization and existing storage keys; the dialog performs no duplicate initialization.
- **Send and countdown**: send pending disables duplicate sends and SMS submission, while an explicit method switch can reach password. HTTP200 with object `success:true` alone starts one 60-second countdown; countdown permits current SMS login. Business/HTTP/JSON/network failures show fixed local text `验证码发送失败，请稍后重试`, leave no countdown and permit deliberate retry. No automatic resend occurs. Phone or method changes invalidate/abort the old send and clear its code/error/countdown. Cancellation does not establish that the provider sent no SMS.
- **Disabled feedback**: `SmsLoginDisabledError` is recognized only for SMS send/login HTTP403 with object `success:false`, exact string `code:SMS_LOGIN_DISABLED` and string `message`; message content is ignored. The current SMS form clears its code/error/countdown, hides SMS and selects password with fixed text `短信登录已停用，请使用账号密码登录`. Password403, unknown or malformed codes and other results keep safe generic feedback. This does not revoke another session or change provider policy. Backend recognition and rollout prerequisites remain in [PortalAuthBff](PortalAuthBff.md#disabled-sms-policy-failures).
- **Lifecycle**: capability, send and login have independent request owners within one generation. Close, successful login, unmount, superseding open or a new account/session invalidate owners before abort and clear password, OTP, errors and timer. Late fetch, JSON, catch and finally callbacks cannot restore SMS/timers, unlock a newer request or persist an obsolete login. Existing username/phone memory remains; no credentials or upstream exception payloads enter logs/storage. Actual login pending still blocks method switching and reentry.
- **Copy and accessibility**: role/pendingAction titles and hints remain. Password uses `current-password`, SMS uses labelled telephone/`one-time-code` inputs, the close button is labelled, and forms retain keyboard Enter. SMS footer describes the method neutrally; capability booleans promise neither automatic account creation, admission nor delivery. Password footer retains the staff administrator-permission reminder.
- **Verification**: `node --test tests/frontend/portal-login.test.cjs` compiles/renders the real SFC, executes all three actual useAuth implementations and controls deferred fetch/JSON/timers/storage. The production-build Chromium runner is `node tests/frontend/portal-login.browser.cjs` with existing external Playwright on `NODE_PATH`; it owns its loopback fixture/profile and checks root/staff prefixes, keyboard, close/Esc/overlay/mobile swipe and desktop/mobile overflow. See the [testing entry](../../../../tests/frontend/README.md#本地受控浏览器); each Portal still runs direct `npm run build`. Synthetic browser responses do not replace the real-host backend contract tests, actual SignaCore deployment, SMS or physical-device acceptance.

#### ChangePasswordDialog

两端“我的”页（`ProfilePanel` 的“修改密码”入口）共用 `common/ChangePasswordDialog.vue`，`visible: boolean` 控制打开，`close` 通知宿主关闭；组件使用当前 Portal 的 `useAuth`（`apiFetch`、`logout`、`showLogin`）与共享 Toast。入口仅认精确 `Password`，后台授权仍由 [PortalAuthBff 合同](PortalAuthBff.md#self-service-password-change) 主责。表单包含当前/新/确认密码及非阻断策略提示；只把前两项原样发送到本站 `POST /api/auth/change-password`，staff 由 apiFetch 加相对部署前缀。

The password requirements appear below the new password field. On submit, the first missing field or mismatched confirmation receives focus and an associated inline alert. Editing clears local validation feedback. Server errors remain form-level messages.

空项/确认不一致不发请求且保留输入供修改。尝试请求后的每种结果清空三项：只有 HTTP200、`code=PASSWORD_CHANGED`、布尔 `success=true` 和字符串 message 才成功，随后关闭、本站既有 logout、固定成功 Toast、打开登录；已知400/403仅接受合同中的 code/status/布尔false/固定message组合，显示固定文本，可重新填写。未知组合、502、网络或解析失败统一提示“暂时无法修改密码，请稍后再试。如果旧密码已无法登录，请使用新密码登录”。401/本地缺失或过期沿用既有 apiFetch 退出行为；取消不能证明服务端未提交。

提交中锁定关闭按钮、遮罩、Esc、拖拽与重复提交。关闭/打开、退出、token/userId/资格变化和卸载同步清空并取消；请求身份和当前会话在 fetch 与 JSON 读取后均校验，迟到的成功/错误/finally不能操作新弹窗或账户。apiFetch 在既有401副作用之前检查调用方 signal，避免取消的旧请求清除新会话。密码不进入存储、URL、日志或提示；成功仅清除本站原有登录数据，不扩展存储模型。

`BaseDrawer` 新增可选 `dismissalLocked?: boolean`（默认false），锁定会同步取消并复位在途拖拽、动画帧和关闭计时器；visible代次及卸载清理阻止旧回调关闭新抽屉。既有消费者默认关闭行为保留。专项 `node --test tests/frontend/portal-change-password.test.cjs` 执行真实脚本和模板；两端构建与受控浏览器步骤见[测试说明](../../../../tests/frontend/README.md)。

### data/（B 级及以上，已全部抽取完成）

The shared full-screen image preview fits each picture between the controls at 100%. On short landscape screens, paging and zoom move to the sides.

**Paging.** The pictures lie in a row that follows the finger or the mouse. The next picture comes in beside the current one while it is dragged. On release the row glides on in the same direction or springs back. A page turns after 64px, or after a shorter flick, unless the finger was on its way back. The first and last picture give less and less instead of wrapping. The arrows and the ← → keys stop there as well, and the arrow that leads nowhere is dimmed but keeps the focus. The pager stays visible, so its number can be seen to change. A drag may also set off from the pager or the toolbar; a press that stays put is left to the button. A tap while the row is still moving only stops it. When a picture is removed, the next one slides in. Every caller with more than one picture gets this.

**Zoom.** 100% is the smallest size everywhere. Pinch, wheel, the buttons, or a double tap or double click (2.5× at that point, and back; a long, narrow picture goes to the full width of the view, at most 800px, and may be enlarged to about twice that). A zoomed picture pans up to its edges, glides on a little when flicked, and never leaves the view. A drag that reaches the edge on its way stops there, so following a line to its end never changes the picture. The next drag, from the edge, turns the page after 64px or a flick. The pager background becomes translucent above 100%. Holding, dragging or pinching a zoomed picture hides the pager unless it has keyboard focus or the drag is moving the row. A pinch below 100% springs back when the fingers lift. The percentage follows the fingers. On a keyboard, + and − zoom, 0 resets, and Home and End go to the first and last picture. The arrows look around an enlarged picture; ← and → turn the page once its edge is in view. Turning the phone keeps the same part of a zoomed picture in the middle. A picture that replaces another one in its place starts at its fitted size. The gesture hint hides when space is tight or the picture is enlarged.

**Loading.** The small picture already on the page stands in at full size, with its annotations, until the large one covers it. Both are drawn at one size: a crop smaller than the screen fills its width, up to 800px, and a photo whose small version is 800px wide already takes the room the large one will. So nothing jumps when the large file arrives. The pictures on either side load their small version at once and the large one after the current picture. A small mark on the lower edge shows that a large picture takes longer than 0.3 s. A picture that fails says so in place and offers 重新加载. The viewer stays open. When an original loads, 已显示原图 replaces 查看原图 for that picture. Changing the picture restores the fitted view and the original action when available.

**Closing.** Besides the ways listed below, the browser's Back, which is also the phone's back gesture, closes the preview and keeps the page underneath (`useBackClose`). The page is then at the picture that was last in view: `RecordPhotoGallery` and the upload detail show it, and grids of thumbnails scroll to it. The control that stands for it gets the focus; callers name it with `returnTo`, because paging may have replaced the one that opened the preview. A picture that had failed in the page is asked for again at that moment. Back takes away one layer at a time: the drawers that open the preview (homework, check-in, record and upload details), every `ConfirmDialog` and every `PracticeDialog` have a layer of their own, and an unsent homework draft asks first. A page is not a layer: Back on an open exam paper or on an extraction's results leaves the portal, as it does on every other page. While photos are chosen for a worksheet or an exam, leaving asks first (`useLeaveGuard`).

| 组件 | 路径 | props / emits | 用途 | 抽取批次 |
|------|------|---------------|------|---------|
| `ImagePreview.vue` | `data/ImagePreview.vue` | props: `visible?: boolean`（默认 false）、`imageUrls?: string[]`（默认 []）、`thumbnailUrls?: string[]`（默认 []）、`initialIndex?: number`（默认 0）、`loadImage?: (index, again?) => Promise<void>` (for parents that read their pictures themselves: called when a picture is needed, fills `imageUrls[index]`; an entry still empty afterwards shows as failed. A retry passes `again`: what is there cannot be shown and has to be read anew), `originalUrls?: string[]`, `loadOriginal?: (index) => Promise<void>`, `inline?: boolean` (inside the parent's own `<dialog>`, which keeps Esc and Tab), `returnTo?: (index) => HTMLElement \| null \| undefined` (the control to focus after closing at that picture; the opener by default)；emits: `update:visible`、`update:index`；slots: `#tools` (optional toolbar controls), `#overlay="{ index, scale }"`（可选，覆盖图片显示框并随缩放/拖动变换，不拦截手势; rendered for every mounted picture, so it must use its own `index`） | 图片预览（全屏）；传入 `thumbnailUrls` 时启用缩略图渐进加载. Gestures: thumbnail, full image and overlay share one transformed stage per picture (`ImagePreviewSlide.vue`), and the pictures share one track (`useSwipeTrack`); both are written through `useFrameTransform` at most once per frame with the settle transition off, so the picture tracks the finger without re-rendering. Pinch zooms around the moving finger midpoint (two fingers also pan); lifting one finger lets the remaining finger keep dragging; the slot's `scale` and the toolbar's buttons update when the gesture ends, the percentage at once, and an unzoomed picture recentres on release. The placeholder is neither blurred nor dimmed and is removed after the full image has faded in, and the preview uses no `backdrop-filter`, so nothing is re-blurred while the picture moves. Closing: besides the close button, a tap or click on the dark area around the picture (more than 28px outside its zoomed and panned box) closes the preview; taps on the picture do nothing. Only a deliberate tap counts: it must be released within 10px of where it went down, and a touch must lift within 500ms. A drag, pan, swipe or second finger cancels it for the whole touch sequence, so a pinch never closes the preview. The toolbar and page controls are not part of that area. Esc closes only the preview: while a non-inline preview is open it catches the key on `window` in the capture phase, so the `BaseDrawer` or modal `<dialog>` underneath stays open and a second Esc closes it | B 级第一批 |
| `EmptyState.vue` | `data/EmptyState.vue` | props: `icon?: 'inbox' \| 'upload' \| 'search' \| 'paper' \| 'book' \| 'chart' \| 'people' \| 'calendar' \| 'check'`、`title: string`、`description?: string`、`actionText?: string`、`compact?: boolean`、`plain?: boolean`；emits: `action` | 空状态占位；`actionText` 非空时显示按钮；`compact` is a single row, `plain` has no dashed slip | B 级第一批 |
| `BaseDrawer.vue` | `data/BaseDrawer.vue` | Props include `visible: boolean`, `maxWidth?: string`, `drawerClass?: string`, `dialogLabel?: string` and `dismissalLocked?: boolean` (default false). Slots include `#header`, `#default` and optional fixed `#footer`. Emits `close`. | Shared drawer with scroll locking. Supplying a dialog label enables modal keyboard handling. | B |
| `StudentSelector.vue` | `data/StudentSelector.vue` | props: 无；emits: `confirm: [student: SharedStudent]`、`cancel: []` | 学生选择器；与账号菜单同款的下拉面板 / 底部面板（见[学生选择器](#学生选择器)），`showSetDefaultAction` 计算属性统一为合并判断 | B 级第二批（随 C/D 级第一批） |
| `RecordDetail.vue` | `data/RecordDetail.vue` | props: `visible: boolean`、`record: RecordItem \| null`、`detailData`、`loading: boolean`、`previewIndex?: number` (the photo follows the picture shown in the viewer)；emits: `retry`、`close`、`open-preview` | 错题详情（teacher 共用；user_portal 保留本地版本，业务差异过大） | C/D 级第一批 |
| `RecordPhotoGallery.vue` / `MistakePhoto.vue` | `data/`, `common/` | props: `images`、`thumbnails`、`index` (v-model)、`paper?`、`canDelete?`、`lazyThumbnails?`；emits: `preview`、`delete`、`reload` (a parent that reads its pictures itself reads this one anew)、`approach`; exposes `resume()` for the viewer's `returnTo` | The pictures of a mistake, a question crop or an exam paper as they stand in the page, swiped on the same track as the viewer. `MistakePhoto` keeps the browser's broken-image icon out: the thumbnail stands in while the larger picture loads, and one that fails says 题图没有加载出来 (本页 for a paper) with 重新加载, or 大图没有加载出来 where the thumbnail still shows. A tile of the strip that failed is asked for again once its picture has loaded or the viewer closes | — |
| `UploadRecordDetail.vue` | `data/UploadRecordDetail.vue` | props: `visible: boolean`、`record: RecordItem \| null`、`detailData`、`loading: boolean`、`showDelete: boolean`；emits: `close`、`delete-image`、`delete-record`、`open-preview`、`reupload` | 学生端上传记录详情；退回后可整组重新提交到 Emenda | C/D 级第三批 |
| `MistakeWorksheetPrint.vue` | `data/MistakeWorksheetPrint.vue` | `records`、`studentId`、`fetcher`、`studentName?`、`subjectName?`、`loadAll?`；暴露 `open()` | Reflows selected confirmed mistakes as an A4 worksheet with selectable text and separate extracted figures; the browser can save it as PDF. | 错题试卷打印 |
| `HomeworkAnnotationThumbnail.vue` | `data/HomeworkAnnotationThumbnail.vue` | props: `imageUrl: string`、`documentJson?: string \| null`、`alt?: string`、`fit?: 'cover' \| 'contain'` (defaults to contain), default slot for a caption below the image；原生 `click` | 作业原图缩略图，透明 Canvas 叠加当前 Annotation Document（ADR-0007）；teacher 详情与 user 作业详情共用 | 学生可见批注 |
| `HomeworkAttachments.vue` | `data/HomeworkAttachments.vue` | Optional `attachments` (nullable), `fetcher` and `studentId` | Student details and teacher review/progress show teacher materials separately from submissions. See [assignment materials](#assignment-materials). | Assignment material |
| `CheckInCalendar.vue` | `data/CheckInCalendar.vue` | Props `view` (`requiredDays`, `windowStart`, `windowEnd`, `submissions`) or null while loading, `loading`, `error`, `today` (local `YYYY-MM-DD`) and `viewer` (`student` default, or `teacher`). Emits `day-click` with the day and `retry`. Optional `#action` slot beside the summary. | Check-in task calendar for the student homework drawer (`CalendarGrid`) and the Teacher 打卡详情 (`StudentCheckInCalendar`). The portal reads the calendar; this draws the summary and one row per week of the window and fills days missing from the read as not checked in. A teacher cannot open today. | Check-in calendar |
| `HomeworkPageNotes.vue` | `data/HomeworkPageNotes.vue` | `marks` for live editor state or `documentJson` for saved marks | Shows a dialog of the current page’s text in document order when available | Both homework portals |
| `HomeworkAnnotationOverlay.vue` | `data/HomeworkAnnotationOverlay.vue` | props: `documentJson?: string \| null`、`scale?: number`（默认 1）, `minimumLineWidth?: number` (defaults to 0) | 填满恰好覆盖一张图片的容器并绘制批注；`scale` 变化 150ms 后按其重绘以保持清晰（`ImagePreview` 在手势结束时才更新 `scale`，手势过程中由 CSS 缩放现有位图，画布上限 1600 万像素），用于 `ImagePreview` 的 `#overlay` (student and read-only teacher homework previews, also used for exams) | 学生可见批注 |
| `VocabularyNotebook.vue` | `data/VocabularyNotebook.vue` | props: `studentId: string`、`fetcher: (url, options?) => Promise<Response>`、`teacher?: boolean` | 学生生词本（ADR-0027）：搜索 Lexarbor 释义、加入、提交新释义审核、移除；`teacher` 切换到 Teacher Portal 路由并允许移除任何条目（user + teacher 共用） | ADR-0027 |
| `VocabularyPlanCount.vue` | `data/VocabularyPlanCount.vue` | Props `value` (words per group), `persisted`, `save(count)`, `minimum?`, `restricted?`, `disabled?`, `note?` and `words?` (words in the plan's books). Emits `editing`. | 每日学习量 card on the student plan page and in the teacher drawer. Shows the daily total and its two halves. Editing offers a stepper that moves by ten, a number field and five amounts at or above `minimum`. With `words` it estimates the days for one pass. | Plan settings |
| `VocabularyPlanScope.vue` | `data/VocabularyPlanScope.vue` | Props `editing`, `action?`, `disabled?`. Emits `toggle`. Slots: default, and `status` beside the title. | 教材 card frame: title, status and the one action. | Plan settings |
| `VocabularyScopeBooks.vue` | `data/VocabularyScopeBooks.vue` | props: `books`、`rows: { bookId, unitIds, locked?, lockedUnitIds? }[]`、`current`、`units`、`unitsLoading?`、`unitsReady?`、`unitsError?`、`booksLoading?`、`booksError?`、`disabled?`；emits: `select-row`、`select-book`、`add-row`、`remove-row`、`toggle-unit`、`whole-book`、`retry-units`、`retry-books` | 背单词学习设置的词书列表（user 学习设置页 + teacher 学习设置抽屉共用）：平时只列计划里的书（顺序号、书名、整本书或 N 个单元）；点“调整单元”才在该书下展开单元（按勾选顺序编号、清空为整本书、约词数）；点“添加词书 / 换书”才出现书名搜索、分类 / 学段 / 年级筛选和只显示书名的书单，已在计划中的书不可选；没有书时直接打开书单。行数据、当前书的单元加载与保存由使用方负责；`locked` 的书（学生看到的老师安排）不能换书或移除，`lockedUnitIds` 不能取消 | 学习设置统一 |

Vocabulary books use the global `.ip-book-cover` class from `ink-paper.css`: a decorative (`aria-hidden`) cover whose `data-tone` (0–4) is the book's catalog position modulo five, so a book keeps its colour in the plan and the catalog. A `<b>` child carries the order number.

#### Assignment materials

- Worksheet and report exercise PDFs use a full-row download target in the portal color. Each row names the file, prevents repeat activation during download and shows a retryable failure beside the affected file. Downloads use the portal session and ignore late responses after a change of learner or attachments.
- 附件 shows a count and uncropped previews. The number and expand icon sit below each image. Three images fit across a phone. Four use two rows in narrow drawers and one row in wide drawers. Activate a tile by pointer or keyboard to open that image in the full-screen gallery.
- 相关链接 groups safe HTTP(S) destinations. Named links show the host below the name. Unnamed links show the host above the path, query and fragment. The title attribute retains the full URL. Links open in a new tab with `noopener noreferrer`. Empty groups and invalid entries are omitted.

#### Paper-based re-practice

Both portals mount the shared practice components in the mistake archive and homework list. See [workflow and service contracts](../../../../docs/integrations/mistake-repractice/design.md). The saved list is the composition draft. `PracticeCard` is the row in the homework lists. It copies the row of the list it sits in: the student row leads with the subject mark, the teacher row with a state seal (`teacher`, and `hideSubject` on a board scoped to one subject). Its facts are the state, 错题重练, 逾期提交 when late, the deadline until the paper is finished, then the counts and the assignment day. The next step is a filled button while the paper waits on the person viewing it: 待提交 (student only), 待批改, 批改失败 and 待确认. In the mistake book, grades read as the backend's `GradeConstants` display names (六年级, 初二, 高一), and cards in one row share a height, with the question directly under the heading and the actions at the foot. `PracticeStats` leads with the latest outcome, then 有重练作业未完成 while a paper with the question is open, then the date and counts as one `.ip-facts` line. 未作答 appears only above zero, and a question never re-practised shows 未重练 and its original errors only. `PracticeQuestion` lines options up as the paper does: four in a row, in pairs or one per line. `PracticeDialog` takes `panel` for a side panel and `sheet` for a short task over the current page (a card on wide screens, a bottom sheet on phones). `PracticeDeliver` forwards, prints and downloads the published PDF, and `PracticeTrail` shows the three composition steps. `PracticeTypeSwitch` is the 全部作业 / 普通作业 / 错题重练 switch above both homework lists. The legacy component below has no active portal entry point.

#### Legacy worksheet print preparation

`MistakeWorksheetPrint.vue` uses the Portal `fetcher` for missing question text and to POST each source crop index to `/api/mistake/{id}/images/{index}/print-figures?studentId=...&size=medium`. The BFF rechecks access before locating complete figures and cropping their original pixels. A `200 application/json` response contains `{ "figures": ["<base64 PNG>", ...] }`: 1–8 independent PNGs in reading order, with at most 16 MiB of decoded PNG bytes in total per response. Only an explicit `204` means no figure; `422` means uncertain or incomplete extraction, and `502` means invalid model output. Legacy single-PNG responses and malformed or oversized collections are rejected rather than silently accepted. At most two requests run concurrently. Every PNG must decode and contain visible content; preparation also waits for rendered image decoding and fonts. Missing or unreadable text, a missing explicitly referenced figure (even after `204`), a blank PNG, or any preparation failure blocks the entire worksheet with the affected question number. Preparation can be cancelled. All object URLs are revoked on failure, cancellation, context change, after printing or unmount; stale work cannot print into a newer context.

The output is teleported to the document body and isolated from Portal layout and theme styles. A named A4 page uses a white background, 14 mm margins and browser-generated page counters. Questions flow by grade and subject, and long questions may continue onto the next page. Every question uses newly numbered, selectable text including its written choices, with only the extracted figures below it. Figures retain source-crop order and their own aspect ratios: each uses its original CSS-pixel size, reduced only to fit within 182 mm × 230 mm. Adjacent figures share a two-column row only when both fit without further shrinking; rows stay together across page breaks. Multiple figures are never combined into a strip or reduced to a shared height limit. Ambiguous leading `number:` text is preserved so ratios are not mistaken for source question numbers. Each group ends with an answer area. Stored originals remain unchanged. Users should check wording, figures and labels in print preview: automated completeness checks can still miss or overcrop a figure.

Both reverse-proxy hops allow 210 seconds for the BFF's 180-second figure extraction deadline. Keep the deployed Nginx configuration aligned with the Portal source configurations.

Verification: `node --test tests/frontend/mistake-worksheet-print.test.cjs tests/frontend/conversation-images.test.cjs`, both Portal builds, and browser PDF inspection with multi-page questions and image failures. Real-data verification must distinguish a locally previewed candidate using the test BFF from an actual deployed Web image.

### composables/

| 文件 | 路径 | 用途 |
|------|------|------|
| `useStudentContext.ts` | `composables/useStudentContext.ts` | provide/inject 模式暴露 `currentStudentId` / `currentStudentIsDefault` / `students` / `selectedStudent` 等；两端 useAuth 内部 provide，共享组件通过 `useStudentContext()` inject 使用 |
| `useToast.ts` | `composables/useToast.ts` | 全局单例 Toast 状态（`toastVisible` / `toastMessage` / `toastType` / `toastId` ref + `showToast(message, type?, duration?)` / `dismissToast` / `pauseToast` / `resumeToast`）。The requested duration is a minimum: longer messages stay up long enough to read (about 8 characters per second, at most 8 s)；两端原 `composables/useToast.ts` 字节级一致，已合并为共享版本，由 `ToastDisplay.vue` 与共享业务组件共用 |
| `useLazyImage.ts` | `composables/useLazyImage.ts` | 基于 IntersectionObserver 的图片懒加载 hook；导出 `useLazyImage(containerRef, options?)` 返回 `{ state: { shouldLoad, loading, loaded, errored }, onLoad, onError }`；两端原 `composables/useLazyImage.ts` 字节级一致（101 行），已合并为共享版本，由两端 `RecordCard.vue` 共用 |
| `useConsoleCopy.ts` | `composables/useConsoleCopy.ts` | 管理端：`useConsoleCopy()` 返回 `{ copied, failed, copy(value) }`，经 `copyText` 复制并短暂标记已复制或复制失败（学生页复制完整学生 ID）；`hasTextSelection()` 让整行可点的表格在选中文字时不打开该行；`avatarTone(key)` 为姓名首字头像返回稳定的 `tone-0`…`tone-4` |
| `usePortalSkin.ts` | `composables/usePortalSkin.ts` | One skin state for the whole page: `{ skin, setSkin }`. The first call reads `localStorage` and listens for `storage` events from other tabs. `setSkin` applies the skin and stores it. Called once from every `main.ts`, and by `SkinPicker` and `ConsoleShell`. See [Skins](#skins) |
| `useFrameTransform.ts` | `composables/useFrameTransform.ts` | Writes a pan/zoom `ViewTransform` (`{ x, y, scale }`) straight to an element's `style.transform` as `translate3d(...) scale(...)`. `schedule(view)` batches gesture moves into one write per animation frame; `apply(view)` writes at once and drops a pending frame (discrete zoom, reset, gesture end); the last transform is re-applied when the target element is replaced. An optional second argument formats the transform. Used by `ImagePreview.vue`, `useSwipeTrack.ts` and the Teacher `ImageAnnotationEditor.vue` so dragging never re-renders the viewer |
| `useSwipeTrack.ts` | `composables/useSwipeTrack.ts` | A row of pictures that moves with the finger: `useSwipeTrack(index, count, { gap, neighbours?, settled? })` returns the `slides` to mount with their `slideStyle`, `trackRef`, and `begin` (returns how far a move under way still had to go) / `drag(dx)` / `release(speed)` for the gesture and `turn(±1)` for buttons. Every change of `index` moves the row one place in the direction asked for, and the slide left behind stays mounted until the move ends. Also exports `resist` (rubber band) and `createSpeedometer`. The component sets the matching `transition: transform .32s` on the track. `useSwipeFrame(index, count, { gap, approach? })` is the same track inside the page, with the pointer handlers for its frame. Used by `ImagePreview.vue`; in the page by `RecordPhotoGallery.vue` and `EmendaOriginalGallery.vue` |
| `useBackClose.ts` | `composables/useBackClose.ts` | `useBackClose(open, close)` gives an open layer one history entry, so the browser's Back or the phone's back gesture closes the topmost layer the way its own close button does. Used by `ImagePreview.vue`, `ConfirmDialog.vue`, `PracticeDialog.vue`, the detail drawers of both portals and the Teacher homework screens |
| `useLeaveGuard.ts` | `composables/useLeaveGuard.ts` | `useLeaveGuard(unsaved)` makes the browser ask before the page is left or reloaded while something is not saved. Used by the Teacher grading, edit and annotation screens and by the Student photo upload for worksheets and exams |
| `useWorkspace.ts` | `composables/useWorkspace.ts` | Loads the signed-in pages as one chunk: `useWorkspace(load)` returns `{ state, start, startWhenIdle, part }`. See [sign-in page loading](#sign-in-page-loading) |
| `useStickyBar.ts` | `composables/useStickyBar.ts` | `useStickyBar(bar)` keeps a sticky bar flush with the portal view's top edge. The view pads its top, so a bar at `top: 0` would stop below that band and let content show above it. Returns `{ stuck, gap, schedule }`: bind `gap` as `--stick-gap` and use `top: calc(-1 * var(--stick-gap, 0px))`; `stuck` is true while the bar is pinned, for a soft edge shadow. The padding is read from the view (it differs by breakpoint and skin); scroll is followed in the capture phase, so the bar may appear after mount. Used by the re-practice book toolbar and the analysis detail back bar |

### utils/

| 文件 | 路径 | 导出 | 用途 |
|------|------|------|------|
| `dateTime.ts` | `utils/dateTime.ts` | `dayLabel`、`momentLabel`、`clockLabel`、`weekdayLabel`、`exactLabel`、`toDate` | How pages write a moment: calendar days in local time (今天 / 明天 / 昨天 / 12月9日, with the year only outside the current year), 24-hour time without seconds, and `exactLabel` (2026年12月11日 周五 15:38) for a `<time>` tooltip. Empty or unreadable values give ''. `record.ts` `formatTime` / `formatDateTime` delegate to it. Used by both portals' homework cards and drawers, record and upload cards and details, the AI tutor history and memories, and the vocabulary statistics |
| `portalSkin.ts` | `utils/portalSkin.ts` | `SKIN_OPTIONS`, `SKIN_STORAGE_KEY`, `DEFAULT_SKIN`, `SKIN_THEME_COLORS`, `normalizeSkin`, `readSkin`, `writeSkin`, `applySkin`, `skinBootScript` | Pure [skin](#skins) rules: unknown values mean paper, the default is stored as no entry, and blocked storage is harmless. `skinBootScript` is the inline `<head>` script that every HTML entry repeats verbatim |
| `homeworkAnnotation.ts` | `utils/homeworkAnnotation.ts` | `parseAnnotationDocument`、`drawAnnotationMark`、`newAnnotationId` 及 Annotation 类型 | 作业批注文档解析与 Canvas 绘制规则（教师编辑器、教师缩略图、学生缩略图与预览共用同一实现）；`newAnnotationId` 仅教师编辑器使用 |
| `imageState.ts` | `utils/imageState.ts` | `vImageState` directive | 放在服务器图片的 `<img>` 上，按加载结果给父级格子设置 `data-image-state="loading\|loaded\|failed"`；换图时重新进入 loading。样式在 `ink-paper.css`。用于作业附件、作业缩略图、上传记录详情、教师作业附件编辑和两个管理端图片网格 |
| `scrollFade.ts` | `utils/scrollFade.ts` | `vScrollFade` directive, `scrollFadeEdges` | Put it on a chip row that scrolls sideways with its scrollbar hidden. It sets `data-scroll-fade="start\|end\|both"` for each edge that still hides content, follows scrolling and size changes, and drops the attribute when every chip fits. The fade is in `ink-paper.css`. Used by the 学情分析 subject pills in both portals and the teacher console's subject filter |
| `url.ts` | `utils/url.ts` | `apiUrl(path: string): string`、`resolveImageUrl(url: string \| undefined \| null): string \| undefined` | BASE_URL 拼接与 `/api/` 路径重映射；teacher_portal 共用（user_portal 因 `BASE_URL='/'` 不需此工具） |
| `sessionRefresh.ts` | `utils/sessionRefresh.ts` | `renewSession`、`usableAccessToken`、`sendWithSession`、`needsRenewal`、`isAccessTokenExpired` | 两端 `useAuth` 的会话自动续期（[ADR-0020](../../../../docs/adr/0020-portal-browser-session-renewal.md)）：access token 缺失、过期或 60 秒内到期时先续期，业务请求 401 时续期一次并只重试一次；同标签页同 Portal 共享一个请求，Web Locks 跨标签页串行；轮换竞态、退出与换账号时丢弃迟到结果；被拒绝时调用方清除本站凭据，暂时失败时保留 refresh token。续期 URL 由各端按自身 API 路径传入（教职端 `apiUrl('api/auth/refresh')`，学生端 `/api/auth/refresh`） |
| `consoleApi.ts` | `utils/consoleApi.ts` | `createConsoleApi(fetch, expire)` → `get`/`post`/`put`/`del`、`ConsoleApiError`、`consoleErrorMessage` | 管理端页面的 JSON 调用（ADR-0030）：读取 `{ success, data }` 信封，失败带服务端 `message` 与 `errorCode`，401 通知会话过期；详见 [AdminConsole.Shared](./AdminConsole.md#frontend) |
| `consoleLists.ts` | `utils/consoleLists.ts` | `ConsoleOption`、`formatDate`、`formatPhone`、`subjectGlyph`、`relativeDay`、`pageWindow`、`orderSubjects` | 管理端列表、学科格与分页共用的格式化（北京时间日期与相对天数、手机号 3-4-4 分组、学科单字、页码窗口、按选项排序学科） |
| `studentLink.ts` | `utils/studentLink.ts` | `buildStudentLink(origin, link)`、`parseStudentLink(search)`、`stripStudentLink(search)` | 教师提醒（催一下）指向学生端 `/?go=vocabulary\|listening\|homework&student=&id=` 的链接：教师端生成，学生端解析后落地并从地址栏移除；未知目标与不合法 id 被忽略。The student screening guide uses `/?go=book-screening` to focus the screening card. See [Student reminders](../../../teacher_portal/docs/modules/StudentNudge.md) |
| `shareText.ts` | `utils/shareText.ts` | `detectShareContext(probe)`、`smsHref(platform, body)` | 按 User-Agent 判断微信 / 企业微信内置浏览器、手机（iOS、iPadOS、Android）或电脑，以及系统分享面板是否可用；`sms:` 正文在 iOS 用 `&body=`、Android 用 `?body=` |
| `shareActions.ts` | `utils/shareActions.ts` | `currentShareContext()`、`copyText(text)`、`openWeChat(onBlocked)`、`openSms(context, body)`、`shareText(text)`、`canShareFile(file)`、`shareFile(file)` | 点击内复制（先选区复制，再 Clipboard API）、打开微信并在 2 秒未离开页面时回调、打开短信 / 信息、调用系统分享面板；`shareFile` 只传文件不带文字（带文字时微信不会出现在面板里），返回 `blocked` 表示点击已过期、需再点一次 |
| `loginQuotePool.ts` | `utils/loginQuotePool.ts` | 激励语管理页的纯函数：按行解析与校验输入、筛选列表、合并候选；类型 `LoginQuote`、`LandingCopy` |
| `loginQuote.ts` | `utils/loginQuote.ts` | `fetchLoginQuote(url)`、`landingTitleLines(text)` | 登录页激励语：匿名读取一句（2 秒超时，失败保留默认文案），单行句子在第一个全角逗号后换行；见 [LoginQuotes](./LoginQuotes.md) |
| `record.ts` | `utils/record.ts` | `getSubjectClass(subject: string): string`、`formatTime(dateStr: string): string`、`formatDateTime(dateStr: string): string` | Subject key for `data-subject` (`math`, `chinese`, …, `default`) + 时间格式化（`formatTime` 今天/昨天/12月9日，`formatDateTime` 加 24 小时时分；均委托 `dateTime.ts`）；两端共有函数抽取为共享版本。teacher_portal 删除本地 `utils/record.ts` 全部引用 `@shared/utils/record`；user_portal 本地 `utils/record.ts` 仅 re-export 共享部分并保留 2 个 user 独有函数（`getTaskEmoji` / `getTaskTypeLabel`） |

> Historical implementation record from before the Assistant Portal was retired.

#### B 级第一批抽取范围

仅抽取三个高优先级组件（ImagePreview / EmptyState / BaseDrawer）：
- **基准版本**：ImagePreview 与 EmptyState 以 user_portal 为基准（功能最全，向后兼容）；BaseDrawer 以 teacher_portal/assistant_portal 为基准（更健壮，对 user_portal 形成隐含 bug 修复）。
- **降级策略**：ImagePreview 通过 `thumbnailUrls.length > 0` 自动分支；EmptyState 通过 `v-if="actionText"` 控制按钮渲染；BaseDrawer 无开关。
- **StudentSelector 推迟**：依赖 `useStudentContext` composable，与 C/D 级组件（ReviewDetail / AppendImages / UploadZone / RecordDetail / RecordList）一并处理。
- **RecordCard 不抽取**：业务逻辑差异显著（task 类型、徽章与 RecordItem 字段不同），强行抽取会引入 4-5 个 `showXxx` 开关与类型复杂度，收益有限。

## 引用方式

各 Portal 需配置两处 alias（vite 构建解析 + tsconfig 类型检查解析）：

1. **`vite.config.ts`** 配置 alias `@shared` → `../../ruoyu.common/frontend/shared`（从各 Portal 的 `frontend/` 目录上溯 2 级到 `src/`，再进入 `ruoyu.common/frontend/shared`，最终解析为 `src/ruoyu.common/frontend/shared`）。
2. **`tsconfig.app.json`** 的 `compilerOptions.paths` 同步配置 `@shared/*`，否则 `vue-tsc -b` 类型检查会报 `Cannot find module '@shared/...'`：

```jsonc
"paths": {
  "@/*": ["./src/*"],
  "@shared/*": ["../../ruoyu.common/frontend/shared/*"]
}
```

引用示例：

```ts
import CloseButton from '@shared/components/common/CloseButton.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
```

> 注：从各 Portal 的 `frontend/` 目录（即 `vite.config.ts` / `tsconfig.app.json` 所在目录）到 `src/ruoyu.common/frontend/shared` 的相对路径是 `../../ruoyu.common/frontend/shared`（不是 `../../../ruoyu.common/frontend/shared`，后者会错误地指向仓库根目录之外）。

### 跨目录 npm 包解析

共享目录 `src/ruoyu.common/frontend/shared/` 不在任何 Portal 的 `node_modules` 向上查找路径上。当某个共享组件直接 `import ... from 'vue'`（例如 `LoginDialog.vue`、`layout/PortalShell.vue`）且被某 Portal 引用时，`vue-tsc` 会因找不到 `vue` 类型声明而报 `TS2307`。

三端均引用了从 `vue` 导入的共享组件（三端都引用 `LoginDialog.vue` 与 `layout/` 下的 PortalShell / ProfilePanel），因此三端的 `tsconfig.app.json` 的 `paths` 中均需追加 `"vue": ["./node_modules/vue"]`，将 `vue` 显式映射到本地 `node_modules`。

- user_portal：已配置（`FloatingParticles.vue` 抽取时添加）。
- teacher_portal / assistant_portal：随 `LoginDialog.vue` 抽取新增配置。

## 抽取原则

1. **S 级（已完成）**：字节级相同组件已抽取至 `common/`，各 Portal 重复文件已删除，三端通过 `@shared` 别名引用，构建通过。
2. **A 级 props 化文案（已完成）**：将 Portal 特有文案（如"教师"/"助教"/"学生"）通过 props 注入。BrandHeader.vue 与 LoginDialog.vue 已抽取至 `common/`，三端重复文件已删除，三端引用 `@shared` 并传 `title` / `role` props，构建通过。
3. **B 级第一批（已完成）**：ImagePreview / EmptyState / BaseDrawer 三个高优先级组件已抽取至 `data/`，通过可选 prop（`thumbnailUrls`、`actionText`）和采用更健壮基准版本（BaseDrawer）控制差异。三端通过 `@shared/components/data/<Component>.vue` 引用，三端本地副本已删除，三端构建通过（user_portal / teacher_portal / assistant_portal）。
4. **B 级第二批（已完成，随 C/D 级第一批一并落地）**：StudentSelector 依赖 `useStudentContext` composable，已随 C/D 级第一批抽取至 `data/StudentSelector.vue`，三端本地副本已删除，三端构建通过。
5. **不抽取**：RecordCard 差异过大，保留 Portal 本地；仅 Portal 独有的组件（如 user_portal 的 `UploadSuccess.vue`）不抽取。

## useStudentContext 抽象（已完成）

### 三端 useAuth 现状

| Portal | 学生 ID 字段 | 来源 | defaultStudentId | selectStudent / setDefaultStudent |
|--------|------------|------|------------------|------------------------------------|
| user_portal | `selectedStudent.value?.id` | students 列表选中 | 真实派生（4 分支：empty/single/default/lastId） | 真实实现（写 localStorage + fetch） |
| teacher_portal | `selectedStudent.value?.id` | students 列表选中 | 同 user | 同 user |
| assistant_portal | `selectedStudent.value?.id` | students 列表选中（与 user_portal 一致） | 真实派生（4 分支：empty/single/default/lastId） | 真实实现（写 localStorage + fetch） |

> 注：三端学生 ID 来源已统一为 `selectedStudent.value?.id`，通过 `useStudentContext().currentStudentId` 暴露给共享组件。assistant_portal 早期版本的 `targetStudentId` / `setTargetStudentId` 手动输入模式已废弃移除。

### useStudentContext 设计方案

**模式**：provide/inject（不用单例）
- 优势：可测试性（测试时 provide mock 实例）、类型安全（`InjectionKey<T>`）、符合 Vue 3 组合式 API 习惯、未来可扩展多实例
- 各 Portal 的 useAuth 内部 provide 一次适配后的 StudentContext，组件层 inject 使用

**路径**：`src/ruoyu.common/frontend/shared/composables/useStudentContext.ts`

**导出接口**：

```ts
import type { InjectionKey, Ref, ComputedRef } from 'vue'
import { inject } from 'vue'

// 共享 Student 接口（最小集合，各 Portal 本地 Student 类型应 extends 此接口）
export interface SharedStudent {
  id: string
  name: string
  isDefault?: boolean
}

export interface StudentContext {
  // 统一学生 ID（三端均取 selectedStudent.value?.id）
  currentStudentId: ComputedRef<string | null>
  // 当前选中学生是否为 default（统一三端语义）
  currentStudentIsDefault: ComputedRef<boolean>
  // StudentSelector 需要的完整字段
  students: Ref<SharedStudent[]>
  selectedStudent: Ref<SharedStudent | null>
  defaultStudentId: Ref<string | null>
  showStudentSelector: Ref<boolean>
  closeStudentSelector: () => void
  selectStudent: (s: SharedStudent) => void
  setDefaultStudent: (id: string | null) => Promise<boolean>
}

export const STUDENT_CONTEXT_KEY: InjectionKey<StudentContext> = Symbol('StudentContext')

export function useStudentContext(): StudentContext {
  const ctx = inject(STUDENT_CONTEXT_KEY)
  if (!ctx) throw new Error('useStudentContext must be used within a component that provides StudentContext')
  return ctx
}
```

> 注：共享 `SharedStudent` 仅包含最小字段（`id`/`name`/`isDefault?`），不依赖各 Portal 本地 Student 类型的扩展字段（如 `taskType`/`returnReason`/`homeworkInfo`/`subjectName`）。各 Portal 的 useAuth 通过 `as unknown as Ref<SharedStudent[]>` 类型断言桥接本地 Student 类型与共享最小接口。

### 各 Portal 适配方式

在 `useAuth()` 函数末尾 provide：

```ts
// user_portal / teacher_portal
provide(STUDENT_CONTEXT_KEY, {
  currentStudentId: computed(() => selectedStudent.value?.id ?? null),
  currentStudentIsDefault: computed(() => !!selectedStudent.value?.isDefault),
  students,
  selectedStudent,
  defaultStudentId,
  showStudentSelector,
  closeStudentSelector,
  selectStudent,
  setDefaultStudent,
} satisfies StudentContext)

// assistant_portal（已统一为学生选择器模式，与 user_portal 一致）
provide(STUDENT_CONTEXT_KEY, {
  currentStudentId: computed(() => selectedStudent.value?.id ?? null),
  currentStudentIsDefault: computed(() => !!selectedStudent.value?.isDefault),
  students,                  // 从 /api/auth/me 真实派生
  selectedStudent,           // 通过 StudentSelector 选择
  defaultStudentId,          // 由 initSelectedStudent 4 分支逻辑派生
  showStudentSelector,
  closeStudentSelector,
  selectStudent,             // 真实实现（写 selectedStudent + localStorage）
  setDefaultStudent,         // 真实实现（POST /api/student/set-default）
} satisfies StudentContext)
```

### StudentSelector showSetDefaultAction 统一逻辑

抽取后统一为（合并三端判断）：

```ts
const showSetDefaultAction = computed(() => {
  if (!selectedId.value) return false
  return selectedId.value !== defaultStudentId.value
    || !selectedStudent.value?.isDefault
})
```

## C/D 级组件抽取方案

### 第一批（已完成）

**落地结果**：`useStudentContext.ts` composable + 4 个组件（StudentSelector / ReviewDetail / AppendImages / RecordDetail）已抽取至 `src/ruoyu.common/frontend/shared/`，三端 useAuth 已 provide StudentContext，9 个本地副本已删除（3 × StudentSelector + 2 × ReviewDetail + 2 × AppendImages + 2 × RecordDetail），三端构建通过（user_portal / teacher_portal / assistant_portal）。

- `useStudentContext.ts` 路径：`src/ruoyu.common/frontend/shared/composables/useStudentContext.ts`
- 4 个组件路径：`src/ruoyu.common/frontend/shared/components/data/{StudentSelector,ReviewDetail,AppendImages,RecordDetail}.vue`
- user_portal RecordDetail.vue 主逻辑未抽取（业务差异过大），仅 AppendImages 引用路径改为 `@shared/components/data/AppendImages.vue`
- 三端 useAuth 通过 `as unknown as Ref<SharedStudent[]>` 类型断言桥接 Portal 本地 Student 类型与共享最小接口 SharedStudent（id/name/isDefault?）

| 组件 | 抽取范围 | 共享路径 | 差异处理 |
|------|---------|---------|---------|
| `StudentSelector.vue` | 三端合并为 1 | `data/StudentSelector.vue` | 仅 1 处 `showSetDefaultAction` 计算属性差异，统一为合并判断 |
| `ReviewDetail.vue` | teacher + assistant 合并为 1（user 无此组件） | `data/ReviewDetail.vue` | 仅 2 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换 |
| `AppendImages.vue` | user + assistant 合并为 1（teacher 无此组件） | `data/AppendImages.vue` | 仅 4 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换 |
| `RecordDetail.vue`（teacher/assistant 版本） | teacher + assistant 合并为 1（user 版本保留本地） | `data/RecordDetail.vue` | 仅 2 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换；保留 `useReanalyzePolling` 依赖（各 Portal 本地 composable，不抽取） |

### 第二批（中等 ROI、需谨慎，本次推进）

| 组件 | 抽取范围 | 差异处理 |
|------|---------|---------|
| `UploadZone.vue` | user + assistant 合并为 1（teacher 无此组件） | 引入 props `studentSelectionMode: 'selector' \| 'manual-input'`：selector 模式（user）保留 `need-select-student` emit + selectedStudent watch + `showLogin('upload')`；manual-input 模式（assistant）渲染 `.upload-zone-prompt` 提示，无 watch，studentId 取 `useStudentContext().currentStudentId` |

#### UploadZone 抽取细节

**模板差异**：
- manual-input 模式：顶部渲染 `<div v-if="studentSelectionMode === 'manual-input' && !currentStudentId" class="upload-zone-prompt">请先在上方输入学生 ID</div>`
- selector 模式：无此提示

**emits 差异**：
- selector 模式：`upload-success`、`need-select-student`、`view-record-list`
- manual-input 模式：`upload-success`、`view-record-list`（不 emit `need-select-student`）

**useAuth 解构差异**：
- selector 模式：`isLoggedIn, showLoginDialog, showLogin, apiFetch`（移除 students/selectedStudent/pendingAction，改用 useStudentContext）
- manual-input 模式：`isLoggedIn, showLoginDialog, showLogin, apiFetch`（移除 targetStudentId，改用 useStudentContext）

**handleFiles 逻辑差异**：
- selector 模式：检查 `students.value.length > 1 && !currentStudentId` 时 emit `need-select-student` 并暂存 pendingFiles
- manual-input 模式：直接 `processFiles(files)`

**selectedStudent watch**：仅 selector 模式保留（监听 currentStudentId 变化触发 pendingFiles 处理）

**showLogin 调用**：
- selector 模式：`showLogin('upload')`（user_portal 原 PendingAction）
- manual-input 模式：`showLogin()`（无参）

**studentId 来源**：统一用 `useStudentContext().currentStudentId`（替代 `selectedStudent.value?.id` 和 `targetStudentId.value`）

**CSS 合并**：以 assistant_portal 为基准（含 `.upload-zone-prompt` 相关样式），user_portal 缺失的样式自然不影响（v-if 不渲染时 CSS 不生效）

### 第三批（本次推进：上传/待处理逻辑收敛）

> 背景：经逐行对比 user_portal 与 assistant_portal 的「上传」与「待处理」两个 tab，确认两端在图片上传、上传记录列表、上传记录详情、追加图片、重新提交等所有端点上无业务差异，唯一差异是学生 ID 来源。assistant_portal 早期实现的 `targetStudentId` 手动输入框是「实现错误」而非业务差异——助教同样需要绑定学生并通过 StudentSelector 选人。本批次统一两端逻辑。

| 组件 / 模块 | 抽取范围 | 共享路径 | 差异处理 |
|------------|---------|---------|---------|
| `UploadRecordDetail.vue` | assistant_portal 本地副本抽取为共享；user_portal 上传类型从本地 `RecordDetail.vue` 切到共享组件 | `data/UploadRecordDetail.vue` | 学生 ID 来源统一为 `useStudentContext().currentStudentId`；空学生 ID 时 toast 提示"请先选择学生"并终止请求 |
| `utils/url.ts`（`apiUrl` + `resolveImageUrl`） | teacher_portal + assistant_portal 合并为 1（user_portal 因 `BASE_URL='/'` 不需此工具，保持原状） | `utils/url.ts` | 字节级相同，无差异处理 |
| assistant_portal `useAuth.ts` | 启用真实 `selectedStudent` / `selectStudent` / `setDefaultStudent` / `initSelectedStudent`（4 分支逻辑）；删除 `targetStudentId` / `setTargetStudentId` / `TARGET_STUDENT_ID_KEY` 及 localStorage 持久化 | — | 与 user_portal 实现对齐 |
| assistant_portal `RecordList.vue` | 删除 `.target-student-bar` 手动输入框；`UploadZone` 改为 `student-selection-mode="selector"`；`targetStudentId.value` 全部替换为 `useStudentContext().currentStudentId` | — | 列表查询 / 上传 / 重新分析前若学生 ID 为空则 toast 提示并终止 |
| assistant_portal `App.vue` | 启用顶部学生 bar 点击打开 StudentSelector；监听 RecordList `@need-select-student` 事件触发 `openStudentSelector` | — | 与 user_portal App.vue 行为一致 |
| user_portal `RecordList.vue` | upload 类型记录详情从本地 `RecordDetail.vue` 切到共享 `UploadRecordDetail.vue`；本地 `RecordDetail.vue` 仅保留 task/mistake/homework 三类分支 | — | 通过 `record.type === 'upload'` 分支判断使用哪个组件 |
| UploadZone `manual-input` 模式 | assistant_portal 切换为 `selector` 模式后，`manual-input` 模式无消费方，作为死代码保留待下一批次清理（不本次移除以缩小改动面） | — | — |

#### UploadRecordDetail 当前行为

学生端用此组件查看 Student 上传记录。组件展示退回原因和图片，通过事件把删除、图片预览和整组重新提交交给父页面。整组重新提交打开 Emenda 拍照入口。组件参数和事件见上方组件清单。

### 不抽取清单（差异过大或业务逻辑分化）

| 组件 | 理由 |
|------|------|
| `RecordDetail.vue`（user_portal 版本） | 业务逻辑与 teacher/assistant 完全不同：支持 task/mistake/homework 多类型（upload 类型已切到共享 `UploadRecordDetail.vue`），含 PDF iframe、删除按钮、追加图片、作业评分、老师评语等；props/emits 不兼容（user 7 个 emit，teacher 3 个），无法用 props 控制 |
| `RecordList.vue` | 三端 tabs 不同（4/3/5）、内嵌组件差异大、useAuth 解构差异大（5/8/10 个字段）、学生科目筛选来源不同；强行抽取会引入 5+ props 和 3+ slots，违背"组件职责单一"原则 |
| `RecordCard.vue` | 前次调研已确认差异过大（user 有 task 分支/processing 徽章/3 个 action 按钮；teacher/assistant 依赖 useReanalyzePolling；状态文案与 RecordItem 类型字段不同） |
| `UploadSuccess.vue` | user + assistant 本地，仅 Portal 独有逻辑 |
| `UploadThumbGrid.vue` | user_portal only: the homework submit and check-in panels share it |

### 风险点

1. **user_portal 单一学生场景的 defaultStudentId 语义**：原 user 在 `students.length === 1` 时自动设 default；assistant 始终 null。`StudentSelector` 的 `showSetDefaultAction` 需统一为"当前选中 ≠ default OR 当前选中非 isDefault"。
2. **assistant_portal 的 selectStudent/setDefaultStudent 空实现**：assistant 端不调用 `openStudentSelector`，StudentSelector 在 assistant 实际是 dead code（`showStudentSelector` 始终 false）。抽取后需保证空实现不触发副作用。
3. **三端 useAuth 单例 + provide 初始化时机**：useAuth 是模块级单例，第一次 `useAuth()` 调用发生在 App.vue 根 setup。provide 必须在最早调用 useAuth 的根组件中触发。
4. **teacher/assistant 的 RecordDetail.vue 合并**：两版本字节级相同，仅 2 处 useAuth 解构差异。但 `useReanalyzePolling` composable 三端都有，未抽取到 shared，未来可一并抽取。
5. **UploadZone 的差异处理**：`need-select-student` 事件 + `pendingAction` 字段是 user_portal 独有功能（多学生时触发外部学生选择器）。需通过 props 控制，并保留两条模板分支。
6. **无 UT 兜底**：三端前端均无 vitest 配置，抽取后依靠 `tests/e2e/` 的生产同构 E2E 测试 + 手动回归验证。涉及纯组件状态时仍应优先补 UT，避免把可隔离逻辑放入慢速 E2E。
7. **`Student` 类型在三端字段不同**：user_portal 有 `taskType`/`returnReason`/`homeworkInfo`；teacher_portal/assistant_portal 有 `subjectName`。共享组件中应仅使用学生 ID 字段（`id`、`isDefault`、`name`），不依赖其他字段。

## Sign-in page loading

A Portal's entry bundle holds the shell, the sign-in page and its dialogs. Everything the signed-in pages need is one separate chunk, listed in each Portal's `src/workspace.ts` and loaded by `useWorkspace`:

- With stored credentials the chunk loads at once, alongside session renewal.
- Otherwise it loads after the sign-in page's `load` event, when the browser is idle. It is usually there before the visitor signs in.
- `App.vue` renders the parts only while the chunk is ready. Until then `WorkspaceStatus.vue` shows 正在加载…. If the chunk fails, it shows 页面内容加载失败 with a 刷新页面 action. The chunk is not asked for again before a reload, because Vite never re-requests a failed stylesheet and the pages would open unstyled. Reloading keeps the session and also recovers a page whose files a release has replaced.

Add a new signed-in component to `workspace.ts` and take it in `App.vue` with `part(m => m.Name)`. A direct import puts it back in the entry bundle. The parts resolve synchronously, so a page's `ref` is available after `nextTick`; `defineAsyncComponent` would break that.

The web fonts' stylesheet lists over 200 files, so `src/fonts.ts` loads after the first paint and system fonts stand in until then. The builds do not inline font files. The landscape has a 960px copy for phones, `river-cranes-small.webp`; re-encode both files when the picture changes.

Run `node --test tests/frontend/portal-workspace.test.cjs`. After building both frontends, run `node --test tests/frontend/portal-workspace.browser.cjs` with the external Playwright runtime.

## Frontend release notice

Each Portal web build embeds its own build ID in the portal and console bundles and ships the same value in `version.json`. Serve the manifest from the web image with `Cache-Control: no-store` at `/version.json`, or `/teacher/version.json` behind the teacher prefix. Rollbacks use the restored image's ID. Existing open pages gain discovery after they first load a build with this feature.

The four entries check on entry, when the page becomes visible, after a Vite preload error and every five minutes while visible. A failed check is silent. A changed ID enables an in-flow notice at the top of the content area once the page is idle at the top. Editing, modal operations, tutor and vocabulary sessions, worksheet drafts and submissions, audio playback and annotation suppress presentation. The notice fades in as a compact card with the title 发现新版本 and a short hint, which is hidden below 340px. The 更新 action spins its icon and reloads the current URL. 稍后 dismisses that release for the entry in the current tab.

After building both frontends, run `node --test tests/frontend/portal-update.browser.cjs` with the repository's external Playwright runtime.

Managed sessions use a per-portal handle and same-origin credentials. A successful server renewal must echo the same handle. Discard late results after logout or an account change. See [the contract](PortalAuthBff.md#managed-renewal-contract).

## Exam report reader

The shared ExamBrowser keeps the gallery mounted when switching between 原卷与批注, 试卷分析 and 关联错题. Use arrow keys, Home or End on the tabs. The list retains its position on return. ExamReport uses the [signed portal projections](MistakeReviewBff.md#exam-report-and-corrections-routes). The teacher editor reads the latest saved version for preview and reuses a stable request key on transport retries. Draft bodies remain in memory. A denied request closes the paper. Changes to account, learner or subject dispose the report and gallery, abort outstanding requests and release image URLs.

ExamReportReader renders version 1 nodes as Vue text and elements. It uses the installed portal KaTeX with trust disabled. The heading outline collapses on phones. Original references open the current gallery and enable marks. Scores inside the report are frozen at publication. The archive heading labels the current score. Corrections in their own tab are the currently confirmed items, paged independently of report history.

## Exam export actions

The shared ExamExport panel is available from 原卷与批注 in both portals. It retains the local standard path and requests independent [complete download options](MistakeReviewBff.md#private-pdf-downloads). Preview checks block publishing when ready is false. Job downloads require matching identity, mode, revision, byte count, PDF signature and SHA-256 before creating an object URL. Use a secure browser context. Closing the viewer aborts outstanding reads. Verify with the exam archive and report browser suites. Set `EXAM_PDF_SAMPLE` to an isolated synthetic PDF for a byte-for-byte transfer check.
