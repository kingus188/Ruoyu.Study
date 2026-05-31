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
teacher_portal/frontend/src/
├── App.vue                          # 主应用，欢迎页 + 抽屉面板
├── main.ts                          # 入口
├── components/
│   ├── BrandHeader.vue              # 品牌头部（Logo + 标题）
│   ├── LoginDialog.vue              # 登录弹窗（手机号+验证码 / SSO）
│   ├── StudentSelector.vue          # 学生选择器
│   ├── BaseDrawer.vue               # 通用抽屉容器
│   ├── CloseButton.vue              # 关闭按钮
│   ├── ImageViewer.vue              # 图片查看器
│   ├── PendingReviewList.vue        # 待审核上传记录列表
│   ├── ReviewDetail.vue             # 审核详情（单条上传记录的错题审核）
│   ├── MistakeEdit.vue              # 错题编辑表单
│   └── RecordList.vue               # 错题本列表
└── types/
    └── index.ts                     # 类型定义
```

---

## 页面布局

### 整体结构

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader（Logo + 标题）                               │
│  学生名称栏（可切换学生）                                   │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  ┌────────────────────────────────────────────────────┐  │
│  │  已登录状态:                                        │  │
│  │  ┌──────────────────────────────────────────────┐  │  │
│  │  │  欢迎区域：头像 + "你好，XX老师"              │  │  │
│  │  │  副标题：教师工作台 · 管理学生学习进度         │  │  │
│  │  └──────────────────────────────────────────────┘  │  │
│  │  ┌──────────────────────────────────────────────┐  │  │
│  │  │  操作卡片:                                     │  │  │
│  │  │  ┌──────────────┐  ┌──────────────┐          │  │  │
│  │  │  │ 错题审核      │  │ 查看错题本    │          │  │  │
│  │  │  │ 审核学生提交   │  │ 浏览学生错题  │          │  │  │
│  │  │  └──────────────┘  └──────────────┘          │  │  │
│  │  └──────────────────────────────────────────────┘  │  │
│  │  退出登录按钮                                       │  │
│  └────────────────────────────────────────────────────┘  │
│                                                          │
│  ┌────────────────────────────────────────────────────┐  │
│  │  未登录状态:                                        │  │
│  │  教师登录提示卡片 → 点击弹出 LoginDialog             │  │
│  └────────────────────────────────────────────────────┘  │
│                                                          │
│  BaseDrawer: 错题审核                                    │
│  ├── PendingReviewList（待审核错题条目列表 + 多选 + 批量审核）│
│  └── ReviewDetail（单条错题审核详情）                      │
│                                                          │
│  BaseDrawer: 错题本                                      │
│  └── RecordList（学生错题记录列表）                       │
│                                                          │
│  LoginDialog / StudentSelector                           │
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

**SSO 流程**：
1. User Portal 点击"我是老师"
2. POST 表单提交 `refreshToken` 到 `/api/auth/sso`
3. Teacher Portal 后端验证 refreshToken，签发新 JWT
4. 前端存储 token 并恢复会话

### 2. 欢迎页与操作入口

| 功能 | 说明 |
|------|------|
| 问候语 | 根据时段显示"早上好/下午好/晚上好" |
| 错题审核入口 | 点击打开审核抽屉 |
| 查看错题本入口 | 仅选中学生后显示，点击打开错题本抽屉 |
| 学生切换 | 顶部学生名称栏，点击弹出 StudentSelector |
| 退出登录 | 清除所有本地状态 |

### 3. 错题审核

| 功能 | 说明 |
|------|------|
| 待审核列表 | 展示待审核的错题条目（含科目、年级、缩略图），支持多选 |
| 批量审核 | 选中多条错题后一键批量确认或批量驳回 |
| 单条审核 | 点击某条错题进入详情，查看原图、编辑属性后确认/驳回 |
| 科目筛选 | 按教师负责的科目筛选待审核错题 |
| 图片查看 | 审核时查看原图和裁剪区域 |

**审核流程（批量模式）**：
1. `PendingReviewList` 加载待审核错题条目列表，每条显示科目、年级、缩略图
2. 教师勾选多条错题
3. 点击底部"批量确认"或"批量驳回"按钮
4. 调用 `POST /api/mistake/batch-review` 批量处理
5. 刷新列表

**审核流程（逐条模式）**：
1. 点击某条错题 → 进入 `ReviewDetail`
2. `ReviewDetail` 展示该错题的完整信息和图片
3. 可编辑属性、确认或驳回
4. 审核完成后返回列表

**审核操作**：
- 批量确认：调用 `POST /api/mistake/batch-review`，body: `{ ids: string[], reviewStatus: 2 }`
- 批量驳回：调用 `POST /api/mistake/batch-review`，body: `{ ids: string[], reviewStatus: 3, reviewComment?: string }`
- 单条确认：调用 `POST /api/mistake/review-item`，body: `{ id, reviewStatus: 2 }`
- 单条驳回：调用 `POST /api/mistake/review-item`，body: `{ id, reviewStatus: 3, reviewComment? }`

### 4. 错题本

| 功能 | 说明 |
|------|------|
| 错题列表 | 展示选中学生的所有错题记录 |
| 筛选 | 按学科、审核状态筛选 |
| 查看详情 | 查看错题图片和完整信息 |
| 编辑 | 修改错题属性 |

### 5. 学生选择器

| 功能 | 说明 |
|------|------|
| 多学生切换 | 教师可关联多个学生（家长角色） |
| 默认学生 | 自动选择 `isDefault=true` 的学生 |
| 影响范围 | 切换学生后刷新错题本列表 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| `/api/auth/sms-login` | POST | 短信验证码登录 |
| `/api/auth/send-sms-code` | POST | 发送验证码 |
| `/api/auth/sso` | POST | SSO 登录（接收 refreshToken） |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/auth/check-teacher` | GET | 检查教师身份 |
| `/api/mistake/pending-items` | GET | 获取待审核错题条目列表（含科目/年级/缩略图） |
| `/api/mistake/batch-review` | POST | 批量审核（确认/驳回多条错题） |
| `/api/mistake/pending-reviews` | GET | 获取待审核上传记录（按上传分组） |
| `/api/mistake/review-detail/:uploadId` | GET | 按上传记录获取错题详情 |
| `/api/mistake/review-item` | POST | 单条审核（确认/驳回） |
| `/api/mistake/complete-review` | POST | 完成上传记录审核 |
| `/api/mistake/list` | GET | 获取学生错题列表 |
| `/api/mistake/:id` | GET | 获取单个错题详情 |
| `/api/mistake/:id/return` | POST | 退回错题 |
| `/api/image/?path=...` | GET | 获取图片 |

---

## 核心类型定义

```typescript
interface Student {
  id: string; name: string; grade?: string; gradeName?: string;
  school?: string; isDefault: boolean;
}

interface TeacherUserInfo {
  id?: string; userId?: string; phone: string; username?: string;
  subjects?: number[]; subjectsName?: string[]; [key: string]: unknown;
}

interface LoginResponse {
  success: boolean; message?: string; accessToken: string;
  refreshToken?: string; userInfo: TeacherUserInfo; isTeacher: boolean;
  students: Student[]; hasStudent: boolean;
}

interface PendingReviewItem {
  id: string; studentId: string; subject: number; subjectName: string;
  grade: number; gradeName: string; sourceUploadId: string;
  thumbnailUrl: string | null; imageUrl: string | null;
  imageCount: number; type: number; errorTypeName: string;
  createdAt: string;
}

interface PendingReviewUpload {
  sourceUploadId: string; studentId: string; subject: number;
  subjectName: string; grade: number; gradeName: string;
  pendingCount: number; totalCount: number; earliestCreatedAt: string;
}

interface SourceRegion {
  sourceImagePath: string;
  boundingBox?: { x1: number; y1: number; x2: number; y2: number; };
}

interface MistakeItemReview {
  id: string; studentId: string; subject: number; subjectName: string;
  grade: number; gradeName: string; sourceUploadId: string;
  sourceRegions: SourceRegion[]; reviewStatus: number;
  reviewStatusName: string; reviewerId: string; reviewedAt: string;
  reviewComment: string; type: number; errorTypeName: string;
  createdAt: string;
}

interface PendingRecordItem {
  id: string; studentId: string; status: number; statusName: string;
  classification: number; imagePaths: string[]; thumbnailUrls: string[];
  imageUrls: string[]; imageCount: number; comments: string;
  createdAt: string; updatedAt: string;
}

interface RecordItem {
  id: string; recordType?: string; type?: string; status: string;
  taskType?: string; thumbnailUrl?: string; imageUrl?: string;
  imageCount: number; subject?: string | number; subjectName?: string;
  grade?: string | number; gradeName?: string; comments?: string;
  description?: string; knowledgePoint?: string; failReason?: string;
  pdfUrl?: string; title?: string; imageUrls?: string[];
  thumbnailUrls?: string[]; errorType?: string | number;
  errorTypeName?: string; createdAt: string; [key: string]: unknown;
}
```

---

## 组件交互关系

```
App.vue
├── BrandHeader
├── StudentSelector（全局）
├── LoginDialog（全局）
│
├── [已登录] 欢迎页
│   ├── 错题审核卡片 → BaseDrawer(PendingReview)
│   │   ├── PendingReviewList（错题条目级列表 + 多选 + 批量审核）
│   │   │   └── @review-item → ReviewDetail
│   │   │       ├── ImageViewer（查看原图）
│   │   │       └── 确认/驳回按钮
│   │   └── CloseButton
│   │
│   ├── 查看错题本卡片 → BaseDrawer(MistakeList)
│   │   ├── RecordList
│   │   └── CloseButton
│   │
│   └── 退出登录
│
└── [未登录] 登录提示 → LoginDialog
```

---

## 设计规范

- **UI 风格**：移动端优先，纯手写 CSS，与 User Portal 视觉统一
- **抽屉**：`BaseDrawer` 通用组件，最大宽度 800px，从右侧滑入
- **审核交互**：审核流程采用列表→详情两级导航，在同一个抽屉内切换
- **图片查看**：`ImageViewer` 支持缩放和区域标注（boundingBox）
- **登录方式**：支持短信验证码和 SSO 两种方式
- **认证**：JWT Token 存 localStorage，fetch 请求自动附加 Authorization Header
- **教师身份**：登录响应中 `isTeacher` 字段控制功能可见性
