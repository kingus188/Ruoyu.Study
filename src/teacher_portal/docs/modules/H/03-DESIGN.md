# Homework (Teacher Portal) — 设计说明 (DESIGN)

## 设计决策

### UI modal vs 新页面

- **选择 modal/drawer**（drawer 更宽，适合多字段表单），沿用 `useModalManager` 模式。
- 不跳转新路由 — 创建任务是"作业本" tab 内的临时操作，完成后回到列表。
- 理由：与教师站点现有交互模式一致（RecordCard 的 preview 也用 modal），降低认知成本。

### 任务类型如何切换

- Modal 顶部用 `<segmented>` / `<radio-group>` 二选一：`通用作业` / `打卡任务`。
- Drawer 使用固定的响应式宽高（桌面最大 560×760，且不超过视口 90% 高度），类型切换只替换字段区域，不改变外框尺寸；小屏和内容溢出由 Drawer 内部滚动承载。
- 类型切换时，表单下半部分**条件渲染**：
  - 通用作业 → 显示 `title` + `deadline (date picker)`；提交时转换为浏览器本地所选日的 `23:59:59.999`
  - 打卡任务 → 显示 `period_mode` + `period_days` + `window_days` + `start_date` + `scoring_model`
- 切换类型不清空已选学生 / 学科。

### 学生选择组件

- 使用教师已加载的学生列表 `useAuth.students: Student[]`（字段: `id`, `name`, `isDefault`）。
- 多选：用 checkbox list 或 multi-select，顶部显示"已选 N 人"。
- 学生列表为空 → 显示"暂无可指派的学生" + 禁用提交。

### 学科选择

- 单学科教师：不显示选择器，自动使用 `teacherSubjects[0]`。
- 多学科教师：显示 select，必选；未选则提交按钮禁用。

### 参数校验（前端级）

| 字段 | 校验规则 | 错误提示 |
|------|---------|---------|
| 学生列表 | count >= 1 | "请选择学生" |
| 学科 | 多学科时已选 | "请选择学科" |
| 标题 | 非空 | "请输入作业标题" |
| period_days | >= 1（打卡任务）| "天数必须 >= 1" |
| window_days | >= period_days | "窗口天数必须 >= 要求天数" |

前端校验是**第一道**；后端返回的 HOMEWORK_* 错误是**兜底**（防绕过前端）。

### 提交流程

```
用户点击"新建任务" → Modal 打开（默认通用作业）
  ↓
用户选学生 + 学科 + 填参数
  ↓
点击"创建"
  ↓
前端校验 → 不通过显示 inline error
  ↓
构造 body:
  通用作业 → POST /api/homework { student_id, subject, title, deadline }
  打卡任务 → POST /api/homework/periodic { student_ids[], subject, title, period_mode, period_days, window_days, start_date, scoring_model }
  ↓
成功 → 关闭 modal，toast "已给 N 名学生创建任务" + homework_id 列表（可复制）
失败 → toast errorCode 对应中文
```

### 响应 envelope

前端解析统一信封 `{ success, data / errorCode, message }`。

### 进度查看

- 创建打卡任务成功后抽屉直接关闭（防重复提交，见上节），进度入口在"作业本"列表：点击打卡任务批次卡片即打开进度。
- 点进度 → 打开 `TaskProgressModal`。该 modal 现在直接展示打卡日历，见下节；`students-progress` 的返回值用于确定学生集合与 chip 上的完成率。

### 查看学生打卡照片

教师需要能看到学生每天交了什么，而 `students-progress` 只返回天数和完成率，不含图片路径。

**为什么不做成"进度表 → 日历"两层**：日历才是教师打开任务真正想看的东西，进度表只是一张通往它的中转页。任务大多只指派给少数几名学生，为一张表多点一次、再退回来换人，纯属绕路。因此 `TaskProgressModal` 打开即渲染日历，学生进度与切换放在同一层的进度条列表里：

- 打开 modal → `GET .../students-progress` → **默认选中第一名学生** → `StudentCheckInCalendar` 调 `GET /api/admin/homework/{id}/student-calendar?studentId=`。两次请求有先后依赖（先拿到 studentId 才能查日历），无法并行；日历区域自带 loading 态，不阻塞 modal 打开。
- `{id}` 沿用进度用的 `representativeHomeworkId`，`teacherId` 由 BFF 注入。
- 日历上方“学生进度”逐行显示每名学生的姓名、进度条、已打卡 / 要求天数与完成率，当前学生高亮；点一行只改 `selectedStudentId`，`StudentCheckInCalendar` 内部 watch 到变化后重新拉日历。单学生任务也显示这一行。
- 日历按整月显示（窗口跨月时逐月显示），周一起始，标题为“YYYY 年 M 月”与窗口起止日期；窗口外的日期淡化，窗口内未来日期为虚线“未到日期”，今天描边，已打卡日期角标为当天图片数。**只有有照片的日期可点**：教师视角只读，没有"今日签到"分支。
- 点日期 → `imagePaths` 映射为 `/api/image?path=...&size=full`（缩略图用 `size=medium` 做渐进占位）→ 复用 `@shared/components/data/ImagePreview.vue`。`ImagePreview` z-index 100 高于 `BaseDrawer` 的 50，大图始终在最上。
- **代价**：最后提交日不在列表中展示。若后续需要更多横向对比字段，应另开入口，不要退回中转页。

### 组件结构

```
RecordList.vue
  └── <template v-if="activeCategory === 'homework'">
        <button @click="openCreateTask">新建任务</button>
      </template>

CreateTaskModal.vue（新建）
  ├── Segmented（类型切换：通用作业 / 打卡任务）
  ├── StudentSelector（学生多选）
  ├── SubjectSelect（条件渲染，多学科时）
  ├── 通用作业字段（title / deadline）
  ├── 打卡任务字段（period_mode / period_days / window_days / start_date / scoring_model）  [条件渲染]
  ├── 提交按钮（loading 态）
  └── 结果面板（仅在存在失败学生时展示：成功项展示 homework_id，失败项展示错误信息）
```

### 状态机（Modal 内）

```
[选择类型] → [选择学生] → [填参数] → [提交中] → [全部成功] → [toast + 清空表单 + 关闭抽屉]
                                           ↘ [部分/全部失败] → [结果面板，可重试]
```

### 防重复提交

- 提交进行中 `isSubmitting = true`，提交按钮置灰，`handleSubmit` 入口再次判定后直接返回。
- 全部成功后立即清空表单并 `emit('close')`：抽屉不再停留在可再次点击"创建"的状态，避免连续点击生成重复任务。
- 通用作业按学生逐个调用：单个学生失败（含网络异常）不中断循环；已创建成功的学生会从选中列表移除，重试只覆盖失败的学生，不会重复创建。
- 打卡任务为单次批量事务，200 即表示整批创建成功，按全部成功处理。
- 打卡进度入口不再挂在结果面板上，改由"作业本"列表点击批次卡片进入（`RecordList.handleViewProgress`）。

## 关键接口签名（前端调用）

```ts
// 创建通用作业
apiFetch('/api/homework', {
  method: 'POST',
  body: JSON.stringify({ student_id, subject, title, deadline })
});

// 创建打卡任务
apiFetch('/api/homework/periodic', {
  method: 'POST',
  body: JSON.stringify({ student_ids, subject, title, period_mode, period_days, window_days, start_date, scoring_model })
});

// 查询打卡进度
apiFetch(`/api/homework/${homeworkId}/students-progress`);

// 查询单个学生的打卡日历（含每日 imagePaths）
apiFetch(`/api/admin/homework/${homeworkId}/student-calendar?studentId=${studentId}`);
```

## 复用资产

| 资产 | 用途 |
|------|------|
| `useAuth.ts` 的 `students` | 学生列表 |
| `useAuth.ts` 的 `teacherSubjects` | 学科列表 |
| `useAuth.ts` 的 `apiFetch` | HTTP 调用 |
| `useModalManager.ts` | Modal 开闭状态 |
| `RecordList.vue` 的 tab 切换机制 | 嵌入 homework tab |

## 边界与异常

- 教师 0 名学生 → 显示"暂无学生"，禁用提交。
- 教师 0 学科 → 显示"未配置任教学科"，不跳转创建。
- 后端 timeout / 500 → 通用错误 toast "创建失败，请稍后重试"。
- 同一学生 + 同名任务不阻止（业务允许重复布置）。
