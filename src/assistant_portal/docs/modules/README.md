# Assistant Portal 模块文档

按业务域组织模块文档。共享逻辑（MistakeReviewBff.Shared / MistakeUploadBff.Shared）文档在 [ruoyu.common BFF 共享库](../../../ruoyu.common/docs/bff-shared/README.md)，本目录只记录助教侧特有逻辑。

## 模块清单

| 模块 | 路径 | 状态 |
|------|------|------|
| Auth | `Auth/`（待补充能力文档） | 已实现（AuthController 6 端点） |
| Admin | `Admin/`（待补充能力文档） | 已实现（AdminController 13 端点） |
| Mistake | [Mistake/](./Mistake/README.md) | 已实现（含本轮 P0/P1 修复） |
| Document | `Document/` | 待实现（下游原 DocLibrary，已迁出为外部仓库 Doctheca，ADR-0012） |
| Quaestura | `Quaestura/` | 待实现（原 QuestionBank，已迁出为外部仓库 Quaestura，ADR-0011） |

## 已有文档

- [Mistake/README.md](./Mistake/README.md) — 助教侧 Mistake 模块（上传 + 审核 + 查看 + 重新分析）
- [Mistake/Design.md](./Mistake/Design.md) — 助教侧特有设计与本轮修复方案
