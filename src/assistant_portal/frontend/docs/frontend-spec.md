# Assistant Portal Frontend Spec

## Administration console

The console is a second Vite entry: `console/index.html` → `src/console/main.ts` → `src/console/ConsoleApp.vue`, built to `dist/console/` and served at `/assistant/console/`. It renders the shared `ConsoleShell` with `api-base="/assistant"` and shares no state, storage or code path with the assistant app. Behavior and deployment: [Administration console](../../docs/modules/AdminConsole.md).

## Independent Emenda review

See the [shared question-editing and confirmation capabilities](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#per-question-review-capabilities) for manual crop, AI proposals, per-item image supplements, and unavailable-service behavior.

Saving a crop, an AI-assisted edit, or a manually added missing question returns to its card in the same upload. Each pending card has one confirmation button. Any authorized learner, teacher or assistant can complete that transition. See the shared contract for subject access, caller revisions and optional regional AI analysis.

The existing Review page adds shared `EmendaWorkspace` in `reviewer` mode alongside the original Mistake queue, without changing top-level navigation or the existing upload/record/archive flows. Options are discovered from the current Portal; disabled capability hides the section. Only the currently selected linked student is queried, and the BFF independently filters current/history questions by permitted subject. New Emenda IDs, counts and records never enter original-flow lists.

The shared workspace receives account/token session identity and the current `apiFetch`. Relative `api/emenda/*` paths are prefixed once by the existing fetcher, preserving `/assistant/` deployment. No browser service keys/hosts or raw upstream paths are used. Ordered crop parts are authenticated blobs; question numbers are escaped text, retain duplicates, and use `未知` when absent. Version selection uses that snapshot's crops. Current lifecycle/root cause and existing text-correction practice records are separate reads.

Assistants can confirm pending questions within their scope. The extraction UI no longer offers routine rejection or whole-upload resubmission. History is read-only, and failures never trigger automatic write replay.

Only pending items in a positive current version show review actions. Requests carry the displayed `expectedVersion` and use Emenda's conditional extraction review endpoint. Version conflicts stay failures; terminal items cannot be reviewed again. Each question has its own item/history read sequence, invalidated at write start, so an older refresh cannot overwrite the post-write state or draft.

Student/account/token changes, logout, close and unmount abort owned work, invalidate late fetch/JSON/blob/finally responses, clear forms, stop bounded read-only polling and revoke blob URLs. Existing queue counts remain unchanged. Behavioral tests and the controlled desktop/375px fixture, with prerequisites and explicit synthetic-data limitations, are documented in the [student frontend Emenda section](../../../user_portal/frontend/docs/frontend-spec.md#independent-emenda-workspace); build this Portal before using `/assistant/`.


## 技术栈

| 技术 | 版本 | 用途 |
|------|------|------|
| Vue 3 | ^3.5.32 | UI 框架 |
| TypeScript | ~6.0.2 | 类型安全 |
| Vite | ^8.0.10 | 构建工具 |
| vue-tsc | ^3.2.7 | 类型检查 |
| @fontsource/inter | ^5.2.8 | 西文字体 |
| @fontsource/noto-serif-sc | ^5.2.8 | 中文字体 |

**不使用**：UI 库（与 Teacher Portal 一致，手写 CSS）、axios（使用原生 `fetch` + `apiFetch` 封装）

## 开发约定

- 通过 `@shared` 别名引用共享组件库（`src/ruoyu.common/frontend/shared/`），保持结构与样式与三端一致；本地仅保留 Portal 独有组件
- 路由：单页应用；登录后通过一级 tab（上传 / 记录 / 审核 / 错题 / 我的）切换，`RecordList` 通过 `category` 属性接收当前数据分类
- 状态：composables（useAuth / useEnumOptions / useReanalyzePolling / useImageFingerprint / useModalManager）；useToast / useLazyImage 走 `@shared/composables/*`
- HTTP：原生 `fetch`，通过 `useAuth().apiFetch` 注入 JWT Bearer 头；`apiUrl` / `resolveImageUrl` 走 `@shared/utils/url`；`getSubjectClass` / `formatTime` / `formatDateTime` 走 `@shared/utils/record`
- 样式：共享 `@shared/styles/ink-paper.css` + 本地角色色 `src/styles/global.css`

## 设计系统（2026-10 Ink & Paper）

三端共用 `src/ruoyu.common/frontend/shared/styles/ink-paper.css`，各 Portal 在 `main.ts` 中先引入它，再引入本地 `styles/global.css`。共享主题提供纸/墨/朱砂色板、Noto Serif SC + Inter 字体栈、旧 CSS 变量映射、Toast/Spinner/弹层动画和 `.ip-page` / `.ip-panel` 等通用类；本地 `global.css` 只覆盖角色主色和页面底色。

| Portal | 角色色 | 主色 |
|--------|--------|------|
| user_portal（家长 / 学生） | 松烟绿 | `#2f6350` |
| teacher_portal（教师） | 靛青 | `#3f5b79` |
| **assistant_portal（助教）** | **赭石** | **`#896531`** |

### 布局与组件

- `PortalShell.vue`：响应式应用壳。桌面 `≥1024px` 显示左侧墨色 rail + 顶栏；更窄显示顶栏 + 底部五项 tabbar。未登录时隐藏导航，展示 `LoginLanding`。
- 各一级页页头：仅保留带短横线的中英文眉题，省略重复的大标题、介绍说明与页头旁注。
- `ProfilePanel.vue`：“我的”页的账号、关联学生、改密与退出。
- `LoginLanding.vue`：未登录欢迎页；登录仍走共享 `LoginDialog`。

三端共用同一套变量名；助教端不再使用 Indigo 蓝紫色板。强调色映射到低饱和的纸感状态色，功能性状态不依赖颜色单独表达。共享样式与组件清单见 [`FrontendShared.md`](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)。

## 页面结构（2026-10 Ink & Paper）

```
PortalShell（共享布局）
├─ 未登录：LoginLanding（纸面欢迎页） + LoginDialog
└─ 已登录
   ├─ 顶栏：学生切换 / 无外框的当前站点与账号菜单（按权限显示切站目标）
   ├─ 上传：双语眉题 + 代传卡片 + UploadZone + 指纹去重/AI/审核步骤
   ├─ 记录：双语眉题 + RecordList(category="uploads", embedded)
   ├─ 审核：双语眉题 + RecordList(category="pending", embedded)
   ├─ 错题：双语眉题 + RecordList(category="mistake", embedded)
   └─ 我的：双语眉题 + ProfilePanel（关联学生、改密、退出）
```

移动端使用底部五项导航，桌面 ≥1024px 使用左侧 rail。`RecordList` 保留原上传、记录、审核、错题、详情与重新分析逻辑；`category` 由一级页传入，`embedded` 隐藏内部一级分类条并适配 `.ip-page`。“审核”页的待审核卡片与教师端一致：显示学生姓名和 AI 根因摘要（`description`，重新分析完成后就地更新），没有摘要时显示“逐条核对原图与 AI 错因”提示。助教端真实前端没有作业数据源，原 `homework` 分类不再出现在一级导航；代码中的占位分类不对外暴露。

### 助教侧关键差异（vs Teacher Portal）

顶栏头像与桌面侧栏账号共用账号菜单。当前站点始终显示；本站 `/me` 新鲜确认当前账号存在有效学生关联时展示学生端，教师身份检查通过后独立展示教师端。个人中心和退出使用本站原逻辑，手机采用底部面板。完整权限、取消、焦点与验证合同见 [共享账号菜单](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#账号菜单与站点权限)。

1. **绑定科目**：`assistantSubjects` 从 `/api/auth/me` 的 `userInfo.subjects` 获取（与教师端 `teacherSubjects` 一致），仅展示授权科目；仅 1 个授权科目时自动选中且不显示筛选条
2. **绑定学生**：与 user_portal 一致，从 `/api/auth/me` 返回的 `students` 列表派生 `selectedStudent`，通过 StudentSelector 共享组件选学生；localStorage 持久化 `lastSelectedStudentId`；StudentContext 的 `currentStudentId` 取自 `selectedStudent.value?.id`；空学生 ID 时 toast 提示并终止请求
3. **新增上传 tab**：第一个 category 为「错题上传」，使用共享 UploadZone（selector 模式）+ AppendImages；本地保留 PreviewGrid / UploadSuccess（Portal 独有逻辑）
4. **上传记录 tab**：使用共享 UploadRecordDetail 组件展示上传记录详情（与 user_portal 共用），学生 ID 来源统一为 `useStudentContext().currentStudentId`
5. **连续切换**：通过共享切换函数到达任一有权限门户；本端接收认证 JSON SSO 并重新检查助教身份
6. **localStorage key 前缀**：`assistantAuthToken` / `assistantRefreshToken` / `assistantData` 等

## 当前阶段

Mistake 模块前端已实现（错题上传 + 错题审核 + 错题查看），构建通过 `npm run build`。

## 鉴权流程

1. 用户访问 `/`，前端检测无 Token，展示 `LoginLanding` 欢迎页（不显示一级导航）；点击登录按钮打开共享登录对话框（LoginDialog），登录后进入默认一级页“上传”。`restoreSession` 用本地 refresh token 换票期间，`isRestoringSession` 为 true，`LoginLanding` 禁用登录按钮并显示“正在恢复登录…”；换票成功直接进入登录态，被拒绝或暂时失败则恢复普通登录按钮。没有本地资料缓存时，`/me` 成功后同样进入登录态并写回缓存；`/me` 进行中退出登录或换账号登录，其迟到结果会被丢弃；`/me` 10 秒未响应即中止，保留已从缓存恢复的状态。
2. 每次打开默认账号密码并读取本门户登录能力，允许时才显示手机号切换；仅向本门户 BFF 发送对应凭据，接口合同见[助教认证](../../docs/modules/Auth/Authentication.md)
3. 登录成功后 Token 存 `localStorage`（`assistantAuthToken`），`apiFetch` 自动注入 `Authorization: Bearer` 头
4. 401 时清除 Token 并回到登录态

两种方式共用原唯一 Token、关联学生和授权科目初始化。共享 [LoginDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md) 在切换、关闭、成功、卸载时清空密码；关闭取消在途认证，迟到结果不保存状态或污染重开弹窗。使用相对 API 路径，支持 `/assistant/` 部署；密码不进入存储或日志。

每次打开重新发现，加载/失败/停用时密码仍可用且不显示短信控件或说明；无能力缓存。当前短信操作遇到严格识别的停用403时返回密码并显示固定说明。发送成功才计时，输入/方式变化和关闭/成功/卸载清空并取消；迟到 fetch/JSON/finally 不能影响新弹窗或账户。完整请求归属、失败与非保证边界只在共享 [LoginDialog 合同](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明)维护。先部署兼容 SignaCore 和三个后端，再部署前端；没有真实短信或部署验收的推定。

本功能隔离回归：仓库根执行 `node --test tests/frontend/portal-login.test.cjs`（先在学生端运行 `npm ci`）；三端各自执行 `npm run build`。浏览器受控验收入口见[测试说明](../../../../tests/frontend/README.md)。

## 自助修改密码

“我的”页仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写），并保留 `aria-label`。恢复后的 `/me` 更新入口资格。三端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。列表共用加载入口在未登录时清空并返回，退出引起的学生/学科 watcher 不会发无 token 请求或产生未处理错误。

当前、新、确认密码只在交互内存中；原样提交当前/新密码，确认不出站，不复制密码策略作阻断。空项/不一致本地提示；请求期间禁止重复提交和关闭（包括移动拖拽）。已知业务失败清空三项后可重新填写；401 沿用本站处理；未知结果提示可能已生效。退出、token/账户/资格变化及卸载取消请求并清空，迟到结果不能影响新会话。完整交互和安全结果识别见共享组件说明，后端权限与结果合同见 [PortalAuthBff](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)。

回归：仓库根 `node --test tests/frontend/portal-change-password.test.cjs` 与既有登录专项；本端 `npm ci && npm run build`。手机/桌面受控验证见[测试入口](../../../../tests/frontend/README.md)。后端先部署；真实 SignaCore 改密及跨设备会话撤销仍需部署验收，其他站点本地 token 不在本站退出范围。

连续切换使用现有登录表单和各门户独立凭据；完整接口、权限和兼容规则见[同域连续切换](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)。
