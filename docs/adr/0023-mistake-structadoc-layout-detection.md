# ADR 0023: Mistake 直接消费 StructaDoc 版面检测

> 消费方自 [ADR-0031](./0031-retire-mistake-to-emenda.md) 起为外部仓库 Emenda 产品；配置键 `Mistake:Layout:*` 与 scoped key `ruoyu-study-layout` 不变，现注入 Emenda 容器。下文为迁出前的记录。

- 状态：Accepted
- 日期：2026-10-25

## 背景

自动拆题工作流的第一步是为学习照片生成版面区块提案：在哪里有内容、每个内容块的边界框是什么。StructaDoc v0.1.13（`6ec800ca729307fd3ac1ccfa8776e6877aef3140`）交付了专用的非归档 `POST /api/v1/layout/detect` 端点：一张 JPEG/PNG 页图进、归一化区域出、同一 HTTP 请求内完成、两端都不持久化任何内容。此前后台仓库内没有任何服务直接消费 StructaDoc（ADR-0009 把文档摄取解析归档给了外部部署；ADR-0012 把该消费关系整体迁出到 Doctheca），`PROJECT.md` 与 `CONTEXT-MAP.md` 也如此声明。

拆题需要这些区块提案保留在 Mistake 域内（后续多模态组题、复核与从原图编辑都依赖它），而 StructaDoc 的 Document/Parse Run 持久化模型与"学习照片不进文档库"的方向不匹配。

## 决策

**Mistake 直接调用专用 layout 端点，建立新的直接外部依赖。** Mistake 使用自有 typed client 调用 `POST /api/v1/layout/detect`，鉴权为 `Authorization: ApiKey` + 部署密钥配置中的专用 scoped credential（`ruoyu-study-layout`，仅 `layout:detect`），基地址为管理员配置；不接受调用方提供 URL 或凭据，不转发终端用户 JWT。不调用 StructaDoc 的 Document/Parse Run 端点，不需要文档库权限，不静默切换商业 API；所选 MinerU Cloud 后端内部的完整抽取是允许的。

**数据归属边界。** Student 保留原图与不可变来源快照（ADR-0015/0016 不变）；Mistake 拥有版面作业与它接受的版面结果（持久化由后续任务交付）；StructaDoc 对该路由不归档任何内容（其云后端的自治任务状态/保留不在该保证范围内）。区块是版面提案，不是题目，也不是学生答错的证据。

**能力开关与失败语义。** `Mistake:Layout:Enabled` 沿用 `Mistake:SourceIntake:Enabled` 家族的启动快照约定，默认关闭；关闭时零 layout 请求、既有处理不变。启用但不可用或不兼容时报告版面阶段失败，不伪造成功。失败按 HTTP 状态 + Problem Details `code` 共同分类（不盲目重试所有 5xx）；单图预算（默认 180 秒，不继承 HttpClient 100 秒默认）与消费端并发上限（默认 4）有界。

**几何契约。** 响应 `width`/`height` 描述提交图像的存储像素帧，区块为 `top-left-origin-normalized` 归一化框；EXIF orientation 1-8 的旋转/镜像映射到显示帧由纯几何模块承担，快照的独立 `imageRotations` 列表仅作为元数据保留，不叠加未证实的额外旋转；旧的整数矩形不被重新解释为归一化框。非法或不兼容输出是阶段错误，合法的显式空结果是有效答案。

## 后果

- 仓库内服务首次直接消费 StructaDoc：`PROJECT.md`、`CONTEXT-MAP.md` 的"无直接消费"声明废止；文档摄取/解析仍归 Doctheca，仅版面检测路由进入本仓库。
- 新增部署配置 `Mistake:Layout:*`（基地址与 scoped credential 来自部署密钥配置，不入库、不入日志明文）。
- 不新建微服务、不部署本地 layout worker、不持有重复的 MinerU 凭据；StructaDoc 端由其自身 `Layout:Backend=mineru-cloud` 与既有 Provider 凭据承担。
- 作业/结果持久化、管理端点与合同发布、集成冒烟由后续任务交付；本决定只锁定客户端契约、几何契约与能力边界。
- 回滚：关闭 `Mistake:Layout:Enabled` 即恢复零请求状态；客户端与几何模块无数据库或对外契约耦合。
