# ADR 0014: Mistake → Student 本地服务身份

> 签发方自 [ADR-0031](./0031-retire-mistake-to-emenda.md) 起为外部仓库 Emenda 产品；wire 合同与 Student 信任环不变。下文为迁出前的记录。
>
> Student 侧的来源扫描、移除、退回回执、来源快照与交接接口及其数据表已于 2026-11-30 删除（Emenda #23 已删除对端，所有表为空）。该服务身份现在只授予 Emenda 持有共享原图的 `originals.hold` 能力（[共享原图](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ImageUpload/ImageUploadSubmit.md)）；`RequireAuthentication`、`SourceSnapshots:Enabled`、`SourceHandoffsEnabled` 开关随之移除。

- 状态：Accepted
- 日期：2026-10-02

## 背景

Worker 没有最终用户上下文，Student 写回调与账户归属查询需要独立服务身份。用户 JWT、studentId 与幂等 operationId 不能证明调用方。SignaCore 当前用户 grant 不能替代此身份；新增其运行时依赖会违反 ADR-0008 的 Student 边界。

## 决策

Mistake Host 以部署 RSA 私钥逐请求签发 RS256 JWT，Student 只信任启动时加载的本地公钥 ring。双方固定 issuer、audience、服务 subject，按精确路由授予独立能力 scope；必须有 kid、iat、nbf、exp，RSA 至少 2048 位，寿命最多 60 秒、时钟偏差 5 秒。无 Authority、JWKS、远端取钥或新增认证数据库。详细 wire 合同与配置由 [Student 服务身份能力](https://github.com/philfanzhou/Studia/blob/main/docs/Integration/Mistake/ServiceIdentity.md) 承载。

私钥保存为部署目录外部文件，目录 0700、秘密 0600，通过 Docker 只读 bind mount 提供；env 只保存非秘密参数与路径。Student 仅挂载公钥。不新增 secret manager。轮换先扩大 Student ring，再切换 Mistake 签发钥匙，等待至少 65 秒后撤旧；ring 与签发配置均是重启后生效的快照。

默认兼容开关保留旧部署。新账户集成路由始终认证，旧 Portal 账户路由保持合同。完成消费者覆盖、安全入站授权和隔离 TLS 演练后才能在真实部署强制启用。TLS 默认必需，HTTP 仅允许显式受控例外，环境名不会降低保护。

## 后果

此机制不把服务身份当最终 reviewer/learner 授权，不改变原业务幂等、墓碑或数据库事务。短期 bearer 在期限内仍可能重放，业务幂等键继续负责防止重复产物。签发失败不匿名重发；错误不泄漏令牌或钥匙。

本决定只覆盖 Mistake→Student 的钥匙存储与协议。PD-003 的 Portal/Identity/OSS 凭据治理和 PD-004 的 Identity gateway 协议继续保留其原范围。真实 55.10 发布与强制启用由父级实施项协调，机制合入不等于环境已启用。旧 Portal 匿名账户面及全局 Identity gateway 不在本决定中迁移。
