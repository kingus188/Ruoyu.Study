---
alwaysApply: false
globs: **/*.vue,**/*.ts,**/*.tsx,**/*.js,**/*.jsx,**/*.css,**/*.scss,**/*.html,**/package.json,**/tsconfig*.json,**/vite.config.*
---
# 前端任务路由

## 触发条件

任务涉及 `*.vue`、`*.ts`、`*.tsx`、`*.js`、`*.jsx`、`*.css`、`*.scss`、`*.html`、`package.json`、`tsconfig*.json`、`vite.config.*`、前端组件或前端页面。

## 项目前端识别

| 前端项目 | 目录 | 技术栈 |
|----------|------|--------|
| admin_portal | `admin_portal/frontend/` | Vue 3 + TS + Element Plus + Axios |
| teacher_portal | `teacher_portal/frontend/` | Vue 3 + TS + 原生 fetch |
| user_portal | `user_portal/frontend/` | Vue 3 + TS |
| QuantumZhou.Identity | `backend/QuantumZhou.Identity/admin_frontend/` | Vue 3 + TS |

## 执行顺序（必须按此）

1. **先读前端文档**：进入目标前端项目的 `frontend/docs/frontend-spec.md`，了解技术栈和项目结构
2. **先读编码规范**：`.agent/rules/coding-policy.md` 第二部分（前端），了解通用前端约定
3. **先读项目 docs**：进入对应后端项目的 `docs/README.md`，了解前后端交互的模块文档
4. **先更新文档**：在改代码前先更新正式文档（问题描述、边界、影响范围、验收方式），再实施变更
5. **再改代码**：遵循项目前端 spec 中定义的技术栈和结构约定
6. **同步回写**：代码变更后回写对应文档，确保文档与代码一致

## 前端编码约定

- 优先阅读目标项目的 `frontend/docs/frontend-spec.md` 作为编码规范
- 沿用项目现有技术栈和目录结构，不擅自引入新 UI 库或新构建方式
- 组件样式保持与现有风格一致
- API 调用沿用项目已有的 HTTP 客户端（Axios / fetch）和错误处理模式

## 优先级

- 若代码事实与文档冲突，以代码为准并回写文档
- 共享规则（所有前端任务自动遵循）：`.agent/rules/execution-baseline-policy.md`
