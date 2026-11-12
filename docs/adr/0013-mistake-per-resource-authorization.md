---
status: accepted
date: 2026-09-30
---

# Mistake 逐资源归属与角色授权矩阵（PD-002 决定 A）

> 所有权迁移：Mistake 服务的上游逐资源授权已随服务迁出（[ADR-0031](./0031-retire-mistake-to-emenda.md)）退役；这些检查现在由 Portal BFF 边界承担。下文为历史决定记录。

## Context

PD-002（图片资源授权与学生归属边界）记录了共享图片端点「已认证即可按请求参数操作」的边界问题：Mistake Host 的全部 18 个 `/api` 业务端点直接信任请求提供的 `studentId`、`reviewerId` 与对象路径——上传/建项/练习/日志使用请求 StudentId，PUT 可改 owner，审核与重分析使用请求 ReviewerId，预签名仅校验 `mistakes/` 前缀，重分析任务持久化请求 studentId 而不与条目归属比对。

前置切片①（IKJEIC，已合入 `91fb253e`）已交付「认证先于授权」的调用方主体：`IdentityService:MistakeApiStrictAuth` 收紧后全部 18 端点要求有效令牌（共享受众或 Admin AppId 受众 scheme，默认匿名兼容窗口）。本 ADR 决定在该主体之上如何赋权。用户已在父项选定 PD-002 方案 A：**学生归属 + 教职代办 + 服务端逐资源核验**。

## Decision

- 新增启动快照开关 `IdentityService:MistakeApiResourceAuth`（共享 `IdentityAuthenticationOptions`，默认 `false`）。`false` 时全部端点行为与基线 `91fb253e` 逐字节一致，无任何授权判定；`true` 时按端点 × 主体矩阵逐资源授权。`resource=true` 且 `MistakeApiStrictAuth=false` 启动失败（资源授权以已认证主体为前提）；`resource=true` 且信任配置缺失/不完整沿用切片①校验启动失败。
- 主体分类（两个已接受 scheme 同规则，role/ClaimTypes.Role 声明，大小写不敏感）：roles 含 `admin` 为 Admin（跨学生管理面）；含 `teacher` 或 `assistant` 为 Staff（审核代办，不取得所有权）；其余已认证主体（含无 role 声明令牌）为 Learner-side，经 `IUploadSourceGateway` 调 Student `GetStudentsByIdentityAccountId(sub)` 按请求解析允许学生集，不缓存。
- 授权矩阵（resource=true）要点：学生本人可见/可删自己条目、练习与处理日志仅 Learner 写入且 studentId 必须等于条目属主；审核、重分析（×3）、手工建项为 Staff/Admin 且 reviewerId 必须等于主体 sub；upload 与 PUT（含 owner 迁移）仅 Admin；列表对 Learner 注入 allowed 学生过滤（缺省 studentId 参数时不跨学生泄漏，TotalCount 一致）；预签名对 Learner 要求对象路径被 allowed 学生条目的 SourceRegions.SourceImagePath 或练习 ImagePaths 以 Ordinal 精确引用，Staff/Admin 保持 `mistakes/` 前缀审核可见性。授权失败一律 HTTP 403；重分析任务持久化以条目 StudentId 为准。
- 失败关闭：Student 能力禁用（`Mistake:Student:Enabled=false`）或归属解析调用失败/超时时，Learner-side 学生范围请求返回明确不可用（503 语义），绝不回退为空集合放行或匿名放行；账号无关联学生（映射为空）→ 学生范围访问 403。归属解析经 typed client 新增的严格变体（失败抛出而非吞成空列表）区分「调用失败」与「空映射」。
- 学科管辖裁决仍留在 Portal BFF `ISubjectResolver`，不在 Mistake 侧复刻；授权判定日志只记录主体 sub、端点、资源 ID 与结果，不含令牌与预签名 URL。

## Consequences

- 参数（studentId、reviewerId、对象路径）在 resource=true 时不再赋权；越权主体/资源组合获得 403。
- 实际启用时点（Ruoyu.Admin 直连调用方 Bearer 升级、跨服务 E2E、回滚演练）属父项切片③，本决定交付机制且默认关闭；回滚 = 置 `false` 重启，无数据迁移。
- 不保证：撤销已签发且未过期的 S3 URL；Staff 对 `mistakes/` 前缀的审核可见性收窄；resource=false 兼容窗口内的任何访问控制。
- PD-002 自 `docs/pending-decisions.md` 迁出；语义矩阵的端点 × 主体 × 结果表原由 Mistake 仓库的 `docs/development/Deployment.md` 安全矩阵承载（已随服务迁出至外部仓库 Emenda，ADR-0031），配置语义见 `src/ruoyu.common/docs/authentication.md`。
- 与 #IKIZY1 的 Mistake→Student 写回调服务凭据协调不受影响：本决定只新增只读归属解析。
