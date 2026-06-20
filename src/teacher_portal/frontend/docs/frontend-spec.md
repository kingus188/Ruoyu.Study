# Teacher Portal 前端 Spec

## 技术栈

| 项目 | 技术 |
|------|------|
| 框架 | Vue 3 + TypeScript |
| UI 库 | 无（纯手写 CSS） |
| HTTP 客户端 | 原生 fetch API |
| 构建工具 | Vite |
| 入口 | `src/main.ts` |

---

## 项目结构

```
src/teacher_portal/frontend/src/
├── App.vue                          # 主应用，Tab 布局（待审核 / 查看）
├── main.ts                          # 入口
├── components/
│   ├── BrandHeader.vue              # 品牌头部（Logo + 标题）
│   ├── LoginDialog.vue              # 登录弹窗（BaseDrawer 包装）
│   ├── StudentSelector.vue          # 学生选择器
│   ├── BaseDrawer.vue               # 通用抽屉容器（支持拖拽关闭）
│   ├── CloseButton.vue              # 关闭按钮
│   ├── ImagePreview.vue             # 图片预览（支持缩放/拖拽/多图切换）
│   ├── RecordCard.vue               # 错题记录卡片
│   ├── ConfirmDialog.vue            # 确认对话框
│   ├── ToastDisplay.vue             # 全局 Toast 显示
│   ├── BatchReviewList.vue          # 批量审核错题列表（含单条编辑）
│   └── RecordList.vue               # 错题本列表（含分类 Tab）
├── composables/
│   ├── useAuth.ts                   # 认证与用户状态
│   ├── useToast.ts                  # Toast 提示
│   ├── useEnumOptions.ts            # 枚举选项加载
│   └── useModalManager.ts           # 模态层管理
├── styles/
│   └── global.css                   # 全局样式（CSS 自定义属性）
├── types/
│   └── index.ts                     # 类型定义
└── utils/
    └── record.ts                    # 工具函数
```

---

## 页面布局

### 整体结构（Tab 布局）

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader（Logo + 标题）                               │
│  TopBar（学生名称 + 退出登录按钮）                         │
│  PageTabs（待审核 / 查看）                                │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  Tab 1: 待审核                                            │
│  └── BatchReviewList（批量审核错题列表）                   │
│      ├── 科目筛选标签                                     │
│      ├── 全选当前页                                       │
│      ├── 每条错题：勾选 + 编辑学科/年级 + 缩略图          │
│      ├── 底部操作栏：批量确认 / 批量驳回                   │
│      └── 分页                                             │
│                                                          │
│  Tab 2: 查看                                              │
│  └── RecordList（错题本 / 作业本）                        │
│      ├── 分类 Tab（错题本 / 作业本）                      │
│      ├── 搜索框                                           │
│      ├── 科目筛选标签（教师科目）                         │
│      ├── RecordCard 列表                                  │
│      └── 分页                                             │
│                                                          │
│  全局覆盖层：                                             │
│  ├── LoginDialog（BaseDrawer）                            │
│  ├── StudentSelector（BaseDrawer）                        │
│  ├── ToastDisplay                                         │
│  └── ImagePreview（图片预览）                             │
└──────────────────────────────────────────────────────────┘
```

### 未登录状态

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader                                             │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  登录提示卡片                                             │
│  ┌────────────────────────────────────────┐              │
│  │  图标                                   │              │
│  │  教师登录                               │              │
│  │  登录后访问教师专属功能                  │              │
│  │  [登录] 按钮                            │              │
│  └────────────────────────────────────────┘              │
│                                                          │
└──────────────────────────────────────────────────────────┘
```

---

## 功能模块详细说明

### 1. 认证与登录

| 功能 | 说明 |
|------|------|
| 短信登录 | 手机号 + 验证码，调用 `/api/auth/sms-login` |
| SSO 登录 | 从 User Portal 跳转，POST refreshToken 到 `/api/auth/sso` |
| Session 恢复 | 页面加载时从 localStorage 恢复 token 和用户数据 |
| Token 过期检测 | 解码 JWT 检查 exp |
| 教师身份验证 | 登录后验证 `isTeacher` 字段 |

### 2. Tab 布局

| Tab | 说明 |
|-----|------|
| 待审核 | 显示 BatchReviewList，教师审核学生提交的错题 |
| 查看 | 显示 RecordList，浏览学生错题本和作业本 |

### 3. 错题批量审核（核心流程）

| 功能 | 说明 |
|------|------|
| 待审核列表 | 展示待审核的错题条目（含科目、年级、缩略图） |
| 单条选择 | 每条错题左侧有复选框，可单独勾选 |
| 单条编辑 | 每条错题可单独编辑学科和年级 |
| 图片查看 | 点击缩略图直接弹出 ImagePreview 查看原图 |
| 批量审核 | 选中多条错题后一键批量确认或批量驳回 |
| 科目筛选 | 按教师负责的科目筛选待审核错题 |

### 4. 错题本

| 功能 | 说明 |
|------|------|
| 分类 Tab | 错题本 / 作业本（作业本为占位） |
| 搜索 | 按学科、知识点搜索，400ms 防抖 |
| 科目筛选 | 按教师负责的科目筛选 |
| 错题列表 | 使用 RecordCard 展示错题记录 |
| 图片预览 | 点击卡片图片弹出 ImagePreview |
| 分页 | 数字页码导航 |

### 5. 学生选择器

| 功能 | 说明 |
|------|------|
| 多学生切换 | 教师可关联多个学生（家长角色） |
| 默认学生 | 自动选择 `isDefault=true` 的学生 |
| 设为默认 | 可将选中学生设为默认 |
| 影响范围 | 切换学生后刷新列表 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| `/api/auth/sms-login` | POST | 短信验证码登录 |
| `/api/auth/send-sms-code` | POST | 发送验证码 |
| `/api/auth/sso` | POST | SSO 登录（接收 refreshToken） |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/mistake/pending-items` | GET | 获取待审核错题条目列表 |
| `/api/mistake/batch-review` | POST | 批量审核（确认/驳回） |
| `/api/mistake/list` | GET | 获取学生错题列表 |
| `/api/student/set-default` | POST | 设置默认学生 |
| `/api/enum-options` | GET | 获取枚举选项 |
| `/api/image/?path=...` | GET | 获取图片 |

---

## 设计规范

- **配色**：Slate 色系（`#1e293b` 主色），CSS 自定义属性
- **布局**：Tab 基础布局，移动端优先
- **抽屉**：BaseDrawer 通用组件，支持拖拽关闭、模态层管理
- **图片预览**：ImagePreview 组件，支持缩放/拖拽/多图切换
- **Toast**：全局 ToastDisplay 组件
- **认证**：JWT Token 存 localStorage，fetch 请求自动附加 Authorization Header
