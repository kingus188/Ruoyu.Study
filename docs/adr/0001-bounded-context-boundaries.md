---
status: accepted
date: 2026-07-30
---

# 按领域语言划分 bounded context

Ruoyu.Study 采用多上下文模型，并以领域语言、数据主责和业务不变量划分边界，而不是把每个微服务或 Portal 自动视为一个 bounded context。该选择避免 Portal 适配逻辑形成伪领域，也防止 Account、Student、Question、Mistake Item 等不同语义被合并。

## Decision

当前确认 8 个上下文：Identity and Access、Teaching Staff、Learner、Mistake Learning、Homework、Question Catalog、Document Library 和 Storage Audit。Vocabulary Catalog 后续已随 Lexarbor 迁出，见 [ADR-0004](./0004-extract-lexarbor.md)。

Teacher 与 Assistant 是 Teaching Staff 中的两种 Staff Membership；Student Profile 与学习图片采集暂时共同属于 Learner。User Portal 是纯 BFF，其他 Portal 只有具备独立语言和不变量的部分承载上下文。

## Considered Options

- **整个仓库一个上下文**：拒绝，因为不同服务对 Account、Student、Question、Mistake Item 和 Document 有独立语言与主责。
- **每个部署单元一个上下文**：拒绝，因为 BFF、共享库和基础设施没有独立业务模型。
- **立即拆分 Learner 与 Learning Intake**：暂缓，当前采集生命周期仍依附 Student；出现非 Student 主体或独立 Intake 生命周期时再评估。
- **Teacher 与 Assistant 分成两个上下文**：暂缓，二者共享 Staff Membership、Subject Assignment 和互斥不变量。

## Consequences

跨领域工作先从根 `CONTEXT-MAP.md` 定位上下文，再读取对应 `CONTEXT.md`。跨上下文决策写入 `docs/adr/`；上下文内部决策写入该上下文的 `docs/adr/`，每个目录独立编号。
