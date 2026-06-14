# ruoyu.student DocsOptimizationPlan 刷新计划

## Summary

本次任务只聚焦一件事：基于 `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs` 的**当前实际状态**，重新校准并刷新

- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\DocsOptimizationPlan.md`

目标不是再次推动整套文档重构，而是让该执行文档真实反映“已经完成了什么、还剩什么、哪些旧反馈已经过时”，并在必要时再补一份可交给其他 AI 执行的提示词。

## Current State Analysis

### 已确认的当前状态

- `modules/` 已经落地，非集成功能文档不再停留在旧目录分散状态。
- `database/` 已经落地，包含：
  - `database/README.md`
  - `database/tables/*`
  - `database/relations.md`
  - `database/migrations.md`
- 根 `README.md` 已经转为文档地图入口。
- `Requirements.md`、`Design.md`、`database.md` 已经进入“过渡期文档”角色，而非主事实源。
- `modules/README.md` 已存在。
- 目录清单显示 `Integration/Portals/TeacherPortalUploadAccess` 已存在；后续需要核实 `Integration/README.md` 是否已同步列出。

### 当前 DocsOptimizationPlan.md 的问题

根据最新文件内容，`DocsOptimizationPlan.md` 已经从“迁移前计划”改成了“当前状态 + 剩余收口项”，并新增了“收口执行记录（2026-06-09）”。

但仍需再做一轮校准，重点是：

1. 检查“仍暂未处理的问题”是否仍然成立。
2. 检查“阶段 2/3/4/5”里的待办是否已经被后续执行记录覆盖。
3. 检查“P0/P1/P2”是否仍然准确，避免把已完成项继续写成待做项。
4. 检查“10. 收口执行记录”是否与当前目录和文件状态一致。
5. 判断是否还需要单独提供新的 AI 执行提示词；如果剩余工作已经很少，则提示词应改为“少量收口项执行提示词”，而不是“大规模重构提示词”。

## Proposed Changes

### 1. 刷新 DocsOptimizationPlan.md 的状态描述

目标文件：

- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\DocsOptimizationPlan.md`

计划调整：

- 把“当前现状评估”进一步对齐到最新目录状态。
- 删除或下调已完成事项，不再把它们保留在“明显不足”或高优先级待办中。
- 重新核准：
  - `2.2 完整性结论`
  - `2.3 评估清单`
  - `3.5 实施方案`
  - `6. 分阶段落地执行计划`
  - `7. 执行优先级`
  - `10. 收口执行记录`

### 2. 把计划文档改成“收口版执行文档”

计划方向：

- 保留它作为执行文档。
- 但风格从“重构计划”进一步收敛为“收口核查单 + 剩余任务单”。

具体做法：

- 将“迁移工作已完成”的事实进一步前置。
- 将剩余事项聚焦到：
  - 过渡期旧文档是否还需要进一步瘦身
  - `database.md` 是否继续保留
  - 模块 DESIGN 文档里的数据库依赖说明是否需要统一格式
  - 顶层总览文档是否还有残余重复

### 3. 仅在必要时补 AI 提示词

如果刷新后仍有明确剩余收口项，则补一份“轻量执行提示词”，用于交给其他 AI。

这份提示词必须满足：

- 只针对收口项，不再描述已经完成的大迁移。
- 明确说明：
  - `modules/`、`Integration/`、`database/` 已存在
  - 不要再重复结构重构
  - 仅处理剩余少量问题
- 保持对已移除范围的硬约束：
  - 不得恢复 `CheckIn`
  - 不得恢复 `WinForm/Desktop`

如果刷新后发现已经没有实质待办，则不再提供执行提示词，只给结论。

## Assumptions & Decisions

- 以 `src/services/ruoyu.student/docs` 的当前真实目录和文件内容为准。
- 以最新的 `DocsOptimizationPlan.md` 现文为基线，不回退到旧版本思路。
- 只在确有必要时提供给其他 AI 的提示词，避免再生成一份过度泛化的执行说明。
- 本次不修改业务代码。
- 本次只允许修改 `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\DocsOptimizationPlan.md`。
- `src/services/ruoyu.student\docs` 下的其他文档全部只读分析，不在本轮计划内直接修改。
- 如果最终判断无需进一步收口，则不再输出执行提示词，只给结论。

## Verification Steps

完成刷新前后，需要检查以下内容：

1. `DocsOptimizationPlan.md` 中列为“剩余问题”的事项，是否与当前目录状态一致。
2. `DocsOptimizationPlan.md` 中“收口执行记录”的文件列表，是否与实际目录和现有文件一致。
3. 若输出新的 AI 提示词，其任务范围是否只覆盖剩余收口项。
4. 提示词中不得出现已经完成的大迁移任务描述。
5. 提示词中不得重新引入：
   - `CheckIn`
   - `学习统计`
   - `WinForm`
   - `Desktop`

## Expected Outcome

完成后应得到：

1. 一份真实反映当前状态的 `DocsOptimizationPlan.md`
2. 一份仅在必要时才提供的、可直接交给其他 AI 的轻量收口提示词
3. 明确结论：当前还剩哪些文档工作，哪些已经完成，无需再次重复推进
