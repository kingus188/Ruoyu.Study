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

## 当前阶段

仅建立目录骨架。后续按模块逐步实现：

1. **Auth 模块**：助教认证（SmsLogin + CheckAssistant + IdentityCallback + assistant_accounts 表）
2. **Mistake 上传/审核模块**：复用 Mistake 服务
3. **Document 模块**：复用 DocLibrary 服务
4. **QuestionBank 模块**：复用 QuestionBank 服务

详见各模块文档（待补充）。
