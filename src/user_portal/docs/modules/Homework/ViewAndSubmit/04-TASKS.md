# Homework (User Portal) — 任务拆解 (TASKS)

## 范围

替换学生站点"作业本" tab 的旧 homework（未使用）为新 homework（查看 + 提交 + 签到）。

## 任务拆解

### 阶段 1：删除旧 homework 代码（先清场）

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| DL-01 | `RecordCard.vue` 删除 5 处 homework 类型引用（L148/L178/L189-190/L316/L415）| pending | `RecordCard.vue` |
| DL-02 | `RecordDetail.vue` 删除 1 处 homework-detail section（L142-157）| pending | `RecordDetail.vue` |
| DL-03 | `RecordList.vue` 删除 homework 分类项 + `loadHomeworkRecords` 函数 | pending | `RecordList.vue` |
| DL-04 | `types/index.ts` 删除 `RecordItem.homeworkInfo` 字段（L58-60）| pending | `index.ts` |
| DL-05 | CSS 删除 `.card-task-icon.homework-task`、`.status-tag.homework` 类 | pending | `global.css` |

### 阶段 2：新建 homework 组件

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| CR-01 | 新建 `HomeworkList.vue`（容器：分组 header + 列表 + 分页）| pending | `HomeworkList.vue` |
| CR-02 | 新建 `HomeworkCard.vue`（单条作业卡片：标题 + 状态 + 学科 + 教师 + 截止日期）| pending | `HomeworkCard.vue` |
| CR-03 | 新建 `CalendarGrid.vue`（打卡日历：7 列网格 + 颜色编码）| pending | `CalendarGrid.vue` |
| CR-04 | 新建 `HomeworkDetail.vue`（详情 drawer：普通作业展示 或 打卡日历 + 签到入口）| pending | `HomeworkDetail.vue` |
| CR-05 | 新建 `SubmitModal.vue`（OSS 图片上传 + 备注 → POST .../submit）| pending | `SubmitModal.vue` |
| CR-06 | 新建 `DailySubmitModal.vue`（单图 + 备注 → POST .../daily-submit）| pending | `DailySubmitModal.vue` |

### 阶段 3：集成 RecordList

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| INT-01 | `RecordList.vue` 把 homework tab 渲染切换为 `<HomeworkList>` | pending | `RecordList.vue` |
| INT-02 | 删除 `RecordList.vue` homework 分类 filter（不再点 RecordCard） | pending | `RecordList.vue` |

### 阶段 4：API 通信层

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| API-01 | 封装 `useHomework.ts`：`fetchHomeworkList` / `fetchHomeworkDetail` / `submitHomework` / `fetchCalendar` / `dailySubmit` | pending | `useHomework.ts` |
| API-02 | 对接学生身份（JWT `sub` → `student_id`，前端不手动传） | pending | `useHomework.ts` |

### 阶段 5：UT/验证

| ID | 任务 | 状态 | 验证文件 |
|----|------|------|---------|
| TS-01 | `npm run build`（vue-tsc + vite build）0 error | pending | - |
| TS-02 | 人工核对 AC-01 ~ AC-09（参 01-FEATURE.md）| pending | - |

## 依赖图

```
DL-01..05 (清场)
  → CR-01..06 (新建组件)
     → INT-01..02 (集成 RecordList)
        → API-01..02 (API 层)
           → TS-01..02 (验证)
```

## 命令速查

```bash
# 构建
cd src/user_portal/frontend && npm run build

# 本地预览
npm run dev
```

## 红线（违反即 fail）

- ❌ 不动 homework 服务后端（教师端已通过 review + UT）
- ❌ 不动错题本 / 上传记录等其他 tab
- ❌ 不动 `BaseDrawer` / `CloseButton` / `EmptyState` / `SkeletonCard` / `pagination` 等共享组件
- ❌ 不用第三方 UI / CSS 库（复用学生站点 Stone 色系变量）
- ❌ 不死编码颜色（用 `--color-accent-*` 变量）
- ❌ 不跳删除步骤（DL-01..05 必须先执行，否则 dangling references）
- ❌ 图片上传复用现有 OSS presigned URL 流程（不接受 base64）
- ❌ 不动 RecordItem 的其他字段（仅删除 homeworkInfo）
- ❌ 不伪造学生 ID（后端从 JWT 校验）

## 工作量估计

| 阶段 | 时间 |
|------|------|
| 阶段 1（删除旧代码）| 0.5 天 |
| 阶段 2（新建 6 组件）| 2 天 |
| 阶段 3（集成）| 0.5 天 |
| 阶段 4（API 层）| 0.5 天 |
| 阶段 5（验证）| 0.5 天 |

总计约 4 天（单 dev）。
