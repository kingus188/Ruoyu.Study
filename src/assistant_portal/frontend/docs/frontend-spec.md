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

- 复制 Teacher Portal + User Portal 组件并适配，保持结构与样式一致
- 路由：单页应用，登录后通过 category tab 切换功能
- 状态：composables（useAuth / useEnumOptions / useReanalyzePolling / useToast / useImageFingerprint）
- HTTP：原生 `fetch`，通过 `useAuth().apiFetch` 注入 JWT Bearer 头
- 样式：CSS 变量 + 全局样式表（`src/styles/global.css`）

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
│  │  · 错题上传: 目标学生 ID 输入框 +    │ │
│  │    UploadZone（来自 user_portal）    │ │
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
2. **不绑定学生**：`selectedStudent` 始终为 null，上传时通过 `targetStudentId` 手动指定目标学生
3. **新增上传 tab**：第一个 category 为「错题上传」，复用 user_portal 的 UploadZone / AppendImages / PreviewGrid / UploadSuccess
4. **移除 SSO**：不走 SSO 跳转，登录校验由后端 callback 机制保证
5. **localStorage key 前缀**：`assistantAuthToken` / `assistantRefreshToken` / `assistantData` 等

## 当前阶段

Mistake 模块前端已实现（错题上传 + 错题审核 + 错题查看），构建通过 `npm run build`。

## 鉴权流程

1. 用户访问 `/`，前端检测无 Token，展示登录对话框（LoginDialog）
2. 用户输入手机号 + 验证码，POST `/api/auth/sms-login`
3. 登录成功后 Token 存 `localStorage`（`assistantAuthToken`），`apiFetch` 自动注入 `Authorization: Bearer` 头
4. 401 时清除 Token 并回到登录态

详见后端 [Auth 模块文档](../../docs/modules/)。
