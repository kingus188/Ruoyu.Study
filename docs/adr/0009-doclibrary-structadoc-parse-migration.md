# ADR 0009: DocLibrary 解析管线迁移到 StructaDoc

- 状态：Accepted（代码实施已完成：解析管线已切换到 StructaDoc，doc-converter 已删除，`PROJECT.md` 与 DocLibrary 文档已同步；部署切换与 vlm 试运行验证尚未执行）
- 日期：2026-09-21

## 背景

DocLibrary 目前自维护整条解析管线：`MinerUPrecisionClient`（mineru.net API v4，URL 提交模式，要求预签名 URL 对 MinerU 公网可达）、`MinerUFileParseWorker`（5 秒轮询 + 数据库状态机）、`MinerUParseOrchestrator`、`PdfSplitService`（大 PDF 分块）、`MinerUResultPersistence`，并经 `RemoteFileConversionService` 调用 doc-converter 做 Office→PDF（doc-converter 的唯一调用方即 DocLibrary）。

外部独立仓库 [philfanzhou/StructaDoc](https://github.com/philfanzhou/StructaDoc)（Apache-2.0，自托管单镜像）提供同等且更强的解析能力：持久化 Parse Run（租约/心跳/重试/取消/崩溃恢复）、MinerU Cloud 签名上传批量适配器与 MinerU Local 适配器、大 PDF 可续传分块与确定性合并、内置 LibreOffice 转换回退（DOCX/PPTX 原生提交）、规范化 Blocks/Assets/Artifacts 与版本化 API。其 ADR-0001 把全文检索与 LLM 元数据划给消费方自建，与 DocLibrary 保留的 OpenSearch 搜索和元数据分析职责吻合。

静态契约对比确认覆盖：双方同为 mineru.net API v4 + Bearer Token；DocLibrary 在用的解析参数（`is_ocr`/`enable_formula`/`enable_table`/`model_version=vlm`）在 StructaDoc Provider 配置中均可表达；签名上传模式还消除了对公网可达预签名 URL 的依赖。StructaDoc 维护者已在其他场景验证其解析链路可用。原 PD-016 记录了本取舍，验证通过后选定全量迁移方案。

## 决策

1. DocLibrary 的文档解析改为调用 StructaDoc 版本化 API（文档上传、Parse Run 创建与查询、Blocks/Markdown/Artifacts 读取）；删除自维护解析管线（上节所列五个组件及相关配置）。
2. 废弃 doc-converter：StructaDoc 内置 LibreOffice 转换回退后不再需要独立转换服务，`src/foundation/doc-converter` 及其构建、部署条目随实施移除。
3. 服务间认证：DocLibrary 使用 scoped API key（`documents:write`、`parses:read`、`parses:write`）调用 StructaDoc；管理员如需直接使用 StructaDoc 管理端，以 SignaCore 作为其 OIDC Provider。
4. 数据主责变化：文档原件与解析产物（Markdown、图片、ZIP、规范化 PDF）由 StructaDoc 主责存储（其本地或 S3 兼容存储）；DocLibrary 只保存 documentId/parseRunId 引用，不得直连 StructaDoc 数据库或对象存储（StructaDoc ADR-0001 边界）。
5. 搜索数据流：DocLibrary 经 StructaDoc API 将 Blocks/Assets 同步进本地表，继续负责 OpenSearch 索引、精确搜索和 LLM 元数据分析。
6. 存量数据：现有 DocumentParse 记录及其 SeaweedFS 对象只读保留，不迁移；新解析一律走 StructaDoc。
7. Provider 配置：StructaDoc 侧 MinerU Cloud Provider 以 `model_version=vlm`、`is_ocr=true`、`enable_formula=true`、`enable_table=true` 配置，对齐现网解析质量。

## 后果

- 部署拓扑新增 StructaDoc 实例；MinerU API token 从 DocLibrary 配置迁至 StructaDoc Provider 配置（secret 注入方式遵循 PD-003 的最终决定）。
- `model_version=vlm` 与批量端点的组合及产出质量，须在实施时以真实文档试运行确认后再切换流量；维护者既有验证不替代本仓库的这次确认。
- DocLibrary 解析的可用性与失败语义依赖 StructaDoc（自标 early development）；Parse Run 状态需映射为 DocLibrary 现有解析状态契约。
- SeaweedFS 不再接收新解析产物；存量只读数据的最终退役另行决策。
- 实施变更必须同步：`PROJECT.md`（子项目清单、服务依赖矩阵、doc-converter 条目、端口表）、DocLibrary `docs/`（overview/modules/Integration/database）、集成与 E2E 测试目标；Assistant Portal 规划中的文档集成直接面向迁移后的 DocLibrary 契约。
- 回滚边界：旧管线代码删除前可回退到自维护管线；删除后回滚需从 git 历史恢复并重建 doc-converter 部署。
