# Assistant Portal Frontend Spec

## 技术栈

| 技术 | 版本 | 用途 |
|------|------|------|
| Vue 3 | ^3.5.32 | UI 框架 |
| TypeScript | ~6.0.2 | 类型安全 |
| Vite | ^8.0.10 | 构建工具 |
| vue-tsc | ^3.2.7 | 类型检查 |
| axios | ^0.27+ | HTTP 请求 |

**不使用**：UI 库（与 Teacher Portal 一致，手写 CSS）

## 开发约定

- 与 Teacher Portal 前端结构一致
- 路由：单页应用，登录后根据 tab 切换
- 状态：composables + provide/inject
- 样式：CSS 变量 + 全局样式表

## 页面结构（规划）

```
┌─────────────────────────────────────────┐
│  Assistant Portal SPA                   │
│  ┌──────────┐  ┌────────────────────┐  │
│  │ 侧边栏    │  │  主内容区           │  │
│  │ - 错题上传│  │  (动态组件:          │  │
│  │ - 错题审核│  │   MistakeUpload /   │  │
│  │ - 文档上传│  │   MistakeReview /   │  │
│  │ - 题库    │  │   DocumentUpload / │  │
│  │ - 助教信息│  │   QuestionBankMgmt) │  │
│  └──────────┘  └────────────────────┘  │
└─────────────────────────────────────────┘
```

## 当前阶段

仅建立骨架。App.vue 显示占位内容，无业务功能。

## 鉴权流程（规划）

1. 用户访问 `/`，前端检测无 Token，展示登录对话框
2. 用户输入手机号 + 验证码，POST `/api/auth/sms-login`
3. 登录成功后 Token 存 `localStorage`，axios 拦截器自动注入 `Authorization` 头
4. 401 时尝试 refresh，失败则跳回登录

详见后端 [Auth 模块文档](../docs/modules/)。
