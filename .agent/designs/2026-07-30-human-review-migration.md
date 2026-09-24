# Ruoyu.Study 阶段三人工审核事项迁移设计

- **状态**：已接受并实施
- **日期**：2026-07-30
- **范围**：历史 `HumanReview.md`、活动引用、唯一待决事项入口
- **前置设计**：[文档治理重构设计](./2026-07-30-documentation-governance.md)

> **后续变更（2026-09-24）**：本文提及的 PD-009、PD-010、PD-011、PD-013 已随 Admin Portal 迁出为外部仓库 Ruoyu.Admin，在该仓库重新编号为 PD-001 至 PD-004，见 [ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md)。`src/admin_portal` 路径在本仓库已不存在。本文保留原始描述作为历史记录，不作为当前运行手册使用。

## 1. 目标

阶段三移除分散在子项目中的长期人工审核文件，同时保证真实未决事项不丢失：

1. 删除空、已完成、已拒绝和已失效的历史记录。
2. 只把当前代码仍能证实、且确实需要用户或架构取舍的事项迁入 `docs/pending-decisions.md`。
3. 合并跨 Portal 重复问题，不保留过期行号、旧 gRPC 描述和泛化代码卫生建议。
4. 已经形成正式规格或测试约束的决定保留在原权威文档，不在待决文件重复。
5. 移除“空批复冻结整个项目”的旧工作流，待决事项只阻塞其明确影响的范围。

本阶段不修改业务代码、配置、数据库、API 或测试实现。

## 2. 审计基线

实施前仓库共有 10 个 `HumanReview.md`：

| 文件 | 处置 |
|---|---|
| `src/assistant_portal/docs/HumanReview.md` | 无事项，删除 |
| `src/services/ruoyu.doclibrary/docs/HumanReview.md` | 已批准重构由 2026-07-22 合并提交完成，删除 |
| `src/ruoyu.common/docs/HumanReview.md` | 全部批复为 C，未形成长期架构约束，删除 |
| `src/services/ruoyu.questionBank/docs/HumanReview.md` | 全部批复为 C，删除 |
| `src/services/ruoyu.homework/docs/HumanReview.md` | 全部批复为 C，删除 |
| `src/services/ruoyu.mistake/docs/HumanReview.md` | 已批准迁移验证保留在测试验收契约；其余 C 项删除 |
| `src/services/ruoyu.student/docs/HumanReview.md` | 两项已批准测试限制保留在测试验收契约；其余 C 项删除 |
| `src/user_portal/docs/HumanReview.md` | 重新核实当前实现，迁移仍有效的取舍，删除旧文件 |
| `src/teacher_portal/docs/HumanReview.md` | 重新核实当前实现，迁移仍有效的取舍，删除旧文件 |
| `src/admin_portal/docs/HumanReview.md` | 重新核实当前实现，迁移仍有效的取舍，删除旧文件 |

## 3. 空批复事项重新核实

### 3.1 User Portal

| 旧编号 | 结论 |
|---|---|
| HR-01 | 已通过 Identity token exchange 校验短信验证码，删除 |
| HR-02 | 匿名访问描述已失效；当前共享图片端点的资源归属边界迁入 PD-002 |
| HR-03 | refresh token 已改为 POST form 传递，URL 泄露描述失效，删除 |
| HR-04 | User Portal 已无对应 AdminController；服务认证问题与 Teacher Portal 合并为 PD-004 |
| HR-05 | Student/Mistake 客户端已迁移为 HTTP client，旧 gRPC channel 描述失效，删除 |
| HR-06 | 泛化代码卫生建议，不是待决产品或架构问题，删除 |
| HR-07 | 未提供可复现分页错误，当前实现与旧描述无法对应，删除 |
| HR-08 | 当前上传哈希缓存仍无容量上限，迁入 PD-015 |
| HR-09 | 前端解码 JWT 只用于 UI 过期判断，后端仍验证签名；旧安全前提不成立，删除 |
| HR-10 | PDF iframe 仍无 sandbox，迁入 PD-014 |
| HR-11 | Homework 仍接受前端传入 studentId，迁入 PD-006 |

### 3.2 Teacher Portal

| 旧编号 | 结论 |
|---|---|
| HR-01 | SSO 已移入共享控制器，但仍由内联脚本写 localStorage，迁入 PD-001 |
| HR-02 | `appsettings.json` 仍含 AppSecret，迁入 PD-003 |
| HR-03 | 本地 ImageController 已移除；共享图片端点的资源归属问题并入 PD-002 |
| HR-04 | Identity gateway 仍使用 AppId/AppSecret 请求头，迁入 PD-004 |
| HR-05 | 共享审核端点仍存在跨分页聚合与逐上传查询，迁入 PD-007 |
| HR-06 | 退回流程仍跨 OSS、Mistake DB 和 Student 服务，迁入 PD-008 |
| HR-07 | 前端保存 refresh token 但过期时只退出登录，与 SSO 会话方案合并为 PD-001 |
| HR-08 | Identity 有全局 IP 限流和 OTP 尝试锁定，但没有手机号维度发送限流，迁入 PD-005 |
| HR-09 | 客户端已迁移为 HTTP client factory，旧 gRPC channel 描述失效，删除 |

### 3.3 Admin Portal

| 旧编号 | 结论 |
|---|---|
| HR-03 | Mistake 列表仍逐学生查询；OSS 审计仍逐对象查库，分别并入 PD-007、PD-010 |
| HR-05 | 手动触发仍使用 fire-and-forget `Task.Run`，迁入 PD-009 |
| HR-06 | AllowedOrigins 为空时仍 AllowAnyOrigin，迁入 PD-011 |
| HR-07 | 已修复，删除 |
| HR-08 | 服务客户端已迁移 HTTP，旧 RpcException 描述失效，删除 |
| HR-09 | 管理前端已有登录、路由守卫和认证请求头，删除 |
| HR-10 | 服务客户端已迁移 HTTP，旧 gRPC interceptor 描述失效，删除 |
| HR-11 | 分配流程仍缺少跨请求幂等边界，迁入 PD-012 |
| HR-12 | 管理前端仍无测试框架，迁入 PD-013 |
| HR-15 | OSS 审计仍全量分页聚合引用路径，迁入 PD-010 |

## 4. 唯一待决事项

`docs/pending-decisions.md` 保存以下 15 个尚未做出的决定：

1. PD-001 Portal SSO 与会话令牌安全模型。
2. PD-002 图片资源授权与学生归属边界。
3. PD-003 服务凭据存储与轮换方式。
4. PD-004 Identity gateway 服务间认证协议。
5. PD-005 短信发送的手机号维度限流。
6. PD-006 Homework 学生身份的权威来源。
7. PD-007 Portal 聚合查询的批量契约。
8. PD-008 错题退回的跨资源一致性。
9. PD-009 OSS 审计任务的可靠调度与互斥。
10. PD-010 OSS 审计全量扫描的扩展策略。
11. PD-011 Admin Portal 未配置 CORS 时的默认策略。
12. PD-012 上传记录分配的幂等与并发策略。
13. PD-013 Admin Portal 前端测试基线。
14. PD-014 User Portal PDF iframe 隔离策略。
15. PD-015 上传哈希缓存的容量与部署模型。

每项必须包含当前证据、影响范围、真实选项、推荐方案和阻塞范围。决定形成后，按内容迁入 ADR、能力文档或实施 Issue，并从该文件移除。

## 5. 活动引用迁移

- `AGENTS.md` 与 documentation policy 改为只允许仓库级 `docs/pending-decisions.md`。
- Claude/Trae 的文档与测试 Agent 不再引用历史 HumanReview。
- Teacher Mistake README 移除已不存在的本地 ImageController 和 HumanReview 链接。
- User Homework 规格把身份缺口链接到 PD-006。
- 自动测试验收契约移除 HR 编号和“其余 40 项均不失败”的宽泛豁免，只保留可由当前代码证实的明确限制。
- 历史设计与实施计划中的 HumanReview 字样作为迁移历史保留，不再构成活动规则或有效入口。

## 6. 验收标准

- 仓库不存在任何有效 `HumanReview.md`。
- 只有一个 `docs/pending-decisions.md`，且不包含已完成、已批准执行或纯代码卫生事项。
- 活动规则、Agent 定义、规格和测试契约不再链接被删除文件。
- 每个待决事项只阻塞其声明的范围。
- 所有本地 Markdown 链接有效。
- 阶段三提交只包含文档和 Agent 配置 Markdown，不包含业务代码或配置变更。
