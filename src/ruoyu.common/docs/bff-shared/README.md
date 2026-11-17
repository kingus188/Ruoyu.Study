# BFF 共享库文档

本目录记录所有 Portal（teacher_portal / user_portal / assistant_portal）共用的 BFF 共享库，以及跨服务共享的 AI 调用共享库的设计、端点清单、UT 策略。各 Portal 文档只需引用本目录路径，并补充各自特有逻辑。

## 共享库清单

| 共享库 | 路径 | 引用方 | 职责 |
|--------|------|--------|------|
| `Ruoyu.Study.MistakeReviewBff.Shared` | `src/Ruoyu.Study.MistakeReviewBff.Shared/` | teacher_portal, assistant_portal | 错题审核 / 查看 / 重新分析端点 |
| `Ruoyu.Study.MistakeUploadBff.Shared` | `src/Ruoyu.Study.MistakeUploadBff.Shared/` | user_portal, teacher_portal, assistant_portal | 图片上传 / 上传记录管理 / 学生待处理端点 |
| `Ruoyu.Study.PortalAuthBff.Shared` | `src/Ruoyu.Study.PortalAuthBff.Shared/` | user_portal, teacher_portal, assistant_portal | Portal 认证 / 学生 / 枚举 / SSO 等公共端点 |
| `Ruoyu.Study.MistakeBff.HttpClients` | `src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/` | 三个 BFF 共享库及 Portal Controller | 共享 Student / Mistake HTTP Client 与 DTO |
| `Ruoyu.Study.AdminConsole.Shared` | `src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/` | user_portal, teacher_portal, assistant_portal | Portal console network boundary, SignaCore administrator hosted login and `AdminConsole` authorization policy (ADR-0030) |
| `Ruoyu.Study.Ai.Shared` | `src/Ruoyu.Study.Ai.Shared/` | mistake（原 doclibrary 已迁出为 Doctheca，ADR-0012） | OpenAI 兼容 API 客户端、SSE 流式读取器、ApiKey 脱敏 |

## 文档入口

- [MistakeReviewBff.Shared — 错题审核共享库](./MistakeReviewBff.md) — 端点清单、ISubjectResolver、重新分析
- [MistakeUploadBff.Shared — 错题上传共享库](./MistakeUploadBff.md) — 端点清单（含 GetImage 图片代理）、三段上传协议、上传记录管理
- [PortalAuthBff.Shared — Portal 认证与公共 BFF 共享库](./PortalAuthBff.md) — SetDefault/EnumOptions/SSO/Identity 调用抽取
- [MistakeBff.HttpClients — HTTP Client 共享库](./MistakeBff.HttpClients.md) — Student / Mistake 客户端、消费方与依赖
- [AdminConsole.Shared — Portal administration console](./AdminConsole.md) — SignaCore administrator sign-in, console API boundary, frontend shell
- [LoginQuotes](./LoginQuotes.md) — 各 Portal 登录页激励语轮换池（ADR-0030）
- [Ai.Shared — AI 调用共享库](./AiShared.md) — OpenAI 兼容 API 客户端、SSE 流式读取器、SensitiveDataMasker
- [UT 策略](./UT-Strategy.md) — 共享库 UT 集中在 common/test，各 Portal 不重复写共享逻辑 UT
- [前端共享组件](./FrontendShared.md) — 跨 Portal 重复前端组件抽取到 `src/ruoyu.common/frontend/shared/`，按级别分批收敛
- [Standalone Emenda extraction](./EmendaExtraction.md) — additive worksheet intake, staff review, learner correction and strict resource authorization; separate from the existing Mistake service.

## 设计原则

1. **共享逻辑单一事实源**：共享库的端点清单、设计、UT 策略只在本文档目录记录一次，各 Portal 文档引用本路径。
2. **Portal 特有逻辑单独记录**：各 Portal 在自己的 `docs/modules/Mistake/` 中只记录 Portal 适配差异（如助教的 `targetStudentId`、教师的 `teacher_subjects` 表）。
3. **共享 UT 集中在 common**：共享库的 UT 在 `src/ruoyu.common/test/` 下对应 Tests 项目中，各 Portal 不重复写共享逻辑 UT。
4. **ISubjectResolver 抽象**：科目权限通过 `ISubjectResolver` 接口解耦，各 Portal 实现自己的 Resolver。
5. **宿主 Portal 负责调用方授权**：共享控制器不判断调用方是谁。User Portal 用学生归属过滤器，Teacher/Assistant Portal 用共享 `StaffPortalAuthorizationFilter` 要求登记的教职人员，见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。
