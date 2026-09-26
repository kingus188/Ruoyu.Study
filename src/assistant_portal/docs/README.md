# Assistant Portal 文档

Assistant Portal 是面向系统对外助教的门户服务，承接助教认证、错题上传与审核、文档与题库上传等能力。

## 入口

| 入口 | 用途 |
|------|------|
| [overview/](./overview/README.md) | 服务级总览 |
| [modules/](./modules/README.md) | 内部业务功能 |
| [Integration/](./Integration/README.md) | 外部系统交互 |
| [database/](./database/README.md) | 数据结构与数据主责 |
| [development/](./development/README.md) | 开发执行支持 |

## 共享逻辑文档

助教端与教师端、学生端共用的 BFF 共享库逻辑文档统一在 ruoyu.common：

- [BFF 共享库文档](../../ruoyu.common/docs/bff-shared/README.md) — MistakeReviewBff.Shared / MistakeUploadBff.Shared / MistakeBff.HttpClients 的端点清单、设计、UT 策略

各模块文档只记录助教侧特有逻辑，引用 common 路径。

## 当前阶段

已完成模块：

1. **Auth 模块**：助教认证（SmsLogin + CheckAssistant + IdentityCallback + assistant_accounts 表）— 已实现
2. **Mistake 上传/审核模块**：复用 Mistake 服务（含本轮 P0/P1 修复）— 已实现
3. **Document 模块**：复用 Doctheca 服务（原 DocLibrary，已迁出为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)，ADR-0012）— 待实现，若落地则为跨仓库 HTTP 调用
4. **Quaestura 模块**：复用 Quaestura 服务（原 QuestionBank，已迁出为外部仓库 [Quaestura](https://github.com/philfanzhou/Quaestura)，ADR-0011）— 待实现，若落地则为跨仓库 HTTP 调用

详见各模块文档。
