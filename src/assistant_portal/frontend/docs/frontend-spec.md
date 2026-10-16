# Assistant Portal Frontend Spec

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
- 路由：单页应用，登录后通过 category tab 切换功能
- 状态：composables（useAuth / useEnumOptions / useReanalyzePolling / useImageFingerprint / useModalManager）；useToast / useLazyImage 走 `@shared/composables/*`
- HTTP：原生 `fetch`，通过 `useAuth().apiFetch` 注入 JWT Bearer 头；`apiUrl` / `resolveImageUrl` 走 `@shared/utils/url`；`getSubjectClass` / `formatTime` / `formatDateTime` 走 `@shared/utils/record`
- 样式：CSS 变量 + 全局样式表（`src/styles/global.css`）

## 设计系统（色板选择）

三端 Portal 共用同一套 CSS 变量名（共 30+ 个变量），仅在 `:root` 取值上差异化，**颜色不通过 props 传入**。组件 CSS 文件三端逐字一致。

| Portal | 色系 | 主色 `--color-brand` | 设计气质 |
|--------|------|----------------------|---------|
| user_portal（学生） | Stone 暖色 | `#44403c` | 亲和、学习感 |
| teacher_portal（教师） | Slate 冷色 | `#1e293b` | 专业、审慎 |
| **assistant_portal（助教）** | **Indigo 蓝紫** | **`#4338ca`** | **辅助、智能** |

### 助教端 Indigo 色板取值

| 变量 | 取值 | 用途 |
|------|------|------|
| `--color-brand` | `#4338ca` | 主品牌色（header、按钮主色） |
| `--color-brand-light` | `#6366f1` | 主色浅调（hover 态） |
| `--color-brand-lighter` | `#818cf8` | 主色更浅（placeholder、轻提示） |
| `--color-surface` | `#f8fafc` | 全局背景（保持冷调浅色） |
| `--color-surface-subtle` | `#eef2ff` | 卡片次级背景（Indigo 染色） |
| `--color-border` | `#e0e7ff` | 边框（Indigo 浅调） |
| `--color-border-hover` | `#a5b4fc` | 边框 hover（Indigo 中调） |
| `--color-text-primary` | `#1e1b4b` | 主文本（Indigo 深调） |
| `--color-text-secondary` | `#3730a3` | 次级文本 |
| `--color-text-tertiary` | `#6366f1` | 三级文本 |
| `--color-text-muted` | `#818cf8` | 弱化文本 |
| `--color-overlay` | `rgba(67, 56, 202, 0.35)` | 遮罩层 |
| body 背景图 | `rgba(224, 231, 255, 0.5)` + `rgba(199, 210, 254, 0.3)` | 双层 radial-gradient |
| shadow 基色 | `rgba(30, 27, 75, ...)` | 阴影 Indigo 深调 |

### 与教师端 Slate 的视觉区分

- 教师端 Slate 色板偏灰冷（`#1e293b` → `#94a3b8`）
- 助教端 Indigo 色板偏蓝紫（`#4338ca` → `#818cf8`）
- 强调色（橙/绿/红/蓝/黄）三端完全一致，避免功能性状态色混淆

### 协作原则（三端共享）

- 三端共用同一套 CSS 变量名（`:root` 中定义）
- 圆角 / 阴影 / 缓动 / 动画时长三端完全一致
- 共享组件库（`src/ruoyu.common/frontend/shared/components/`）三端通用
- 若新增端，需选定第四种独立色系，避免与现有色板冲突

## 页面结构

```
┌─────────────────────────────────────────┐
│  Assistant Portal SPA (App.vue)          │
│  ┌─────────────────────────────────────┐ │
│  │  BrandHeader（若愚智库 · 助教）      │ │
│  └─────────────────────────────────────┘ │
│  ┌─────────────────────────────────────┐ │
│  │  RecordList（4 个 category tab）     │ │
│  │  ┌────────────────────────────────┐ │ │
│  │  │ 错题上传 │ 待审核 │ 错题本 │作业│ │ │
│  │  └────────────────────────────────┘ │ │
│  │                                      │ │
│  │  · 错题上传: UploadZone（共享组件）  │ │
│  │    + 顶部学生选择器（StudentSelector）│ │
│  │  · 待审核: RecordCard → ReviewDetail │ │
│  │  · 错题本: RecordCard → RecordDetail │ │
│  │    （含 AI 重新分析轮询）            │ │
│  │  · 作业本: 占位（暂未实现）          │ │
│  └─────────────────────────────────────┘ │
│  LoginDialog / StudentSelector / Toast  │
└─────────────────────────────────────────┘
```

### 助教侧关键差异（vs Teacher Portal）

1. **绑定科目**：`assistantSubjects` 从 `/api/auth/me` 的 `userInfo.subjects` 获取（与教师端 `teacherSubjects` 一致），仅展示授权科目；仅 1 个授权科目时自动选中且不显示筛选条
2. **绑定学生**：与 user_portal 一致，从 `/api/auth/me` 返回的 `students` 列表派生 `selectedStudent`，通过 StudentSelector 共享组件选学生；localStorage 持久化 `lastSelectedStudentId`；StudentContext 的 `currentStudentId` 取自 `selectedStudent.value?.id`；空学生 ID 时 toast 提示并终止请求
3. **新增上传 tab**：第一个 category 为「错题上传」，使用共享 UploadZone（selector 模式）+ AppendImages；本地保留 PreviewGrid / UploadSuccess（Portal 独有逻辑）
4. **上传记录 tab**：使用共享 UploadRecordDetail 组件展示上传记录详情（与 user_portal 共用），学生 ID 来源统一为 `useStudentContext().currentStudentId`
5. **移除 SSO**：不走 SSO 跳转，登录校验由后端 callback 机制保证
6. **localStorage key 前缀**：`assistantAuthToken` / `assistantRefreshToken` / `assistantData` 等

## 当前阶段

Mistake 模块前端已实现（错题上传 + 错题审核 + 错题查看），构建通过 `npm run build`。

## 鉴权流程

1. 用户访问 `/`，前端检测无 Token，展示登录对话框（LoginDialog）
2. 每次打开默认账号密码，可切换手机号验证码；仅向本门户 BFF 发送对应凭据，接口合同见[助教认证](../../docs/modules/Auth/Authentication.md)
3. 登录成功后 Token 存 `localStorage`（`assistantAuthToken`），`apiFetch` 自动注入 `Authorization: Bearer` 头
4. 401 时清除 Token 并回到登录态

两种方式共用原唯一 Token、关联学生和授权科目初始化。共享 [LoginDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md) 在切换、关闭、成功、卸载时清空密码；关闭取消在途认证，迟到结果不保存状态或污染重开弹窗。使用相对 API 路径，支持 `/assistant/` 部署；密码不进入存储或日志。

本功能隔离回归：仓库根执行 `node --test tests/frontend/portal-login.test.cjs`（先在学生端运行 `npm ci`）；三端各自执行 `npm run build`。浏览器受控验收入口见[测试说明](../../../../tests/frontend/README.md)。

## 自助修改密码

顶栏“退出”前仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写）；手机隐藏文字时保留 `aria-label`。恢复后的 `/me` 更新入口资格。三端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。列表共用加载入口在未登录时清空并返回，退出引起的学生/学科 watcher 不会发无 token 请求或产生未处理错误。

当前、新、确认密码只在交互内存中；原样提交当前/新密码，确认不出站，不复制密码策略作阻断。空项/不一致本地提示；请求期间禁止重复提交和关闭（包括移动拖拽）。已知业务失败清空三项后可重新填写；401 沿用本站处理；未知结果提示可能已生效。退出、token/账户/资格变化及卸载取消请求并清空，迟到结果不能影响新会话。完整交互和安全结果识别见共享组件说明，后端权限与结果合同见 [PortalAuthBff](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)。

回归：仓库根 `node --test tests/frontend/portal-change-password.test.cjs` 与既有登录专项；本端 `npm ci && npm run build`。手机/桌面受控验证见[测试入口](../../../../tests/frontend/README.md)。后端先部署；真实 SignaCore 改密及跨设备会话撤销仍需部署验收，其他站点本地 token 不在本站退出范围。
