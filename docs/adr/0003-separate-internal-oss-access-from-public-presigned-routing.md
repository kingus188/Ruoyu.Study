---
status: accepted
date: 2026-08-01
---

# 分离 OSS 内部访问与公共预签名路由

## Context

SeaweedFS 最初与应用运行在同一 Docker 网络中，后端和各 Portal Nginx 都直接依赖 `ruoyu-seaweedfs:8333`。SeaweedFS 迁移到独立服务器后，后端需要通过可配置的 IP 和端口访问，同时浏览器仍需复用 `https://ry.zhoufan.asia/oss/...`，避免新增公网域名和证书。

S3 SigV4 会签入请求 Host 和对象路径，不能先用内部地址生成签名，再简单替换为公共域名。

## Decision

- `Oss:InternalEndpoint` 和 `Oss:InternalSecure` 只用于后端实际 S3 操作。
- `Oss:PublicBaseUrl` 用于建立独立的预签名客户端。签名使用公共 scheme 和 authority；其路径前缀（当前为 `/oss`）在签名生成后插入。
- `https://ry.zhoufan.asia/oss/*` 由 User Web Nginx 作为仓库内唯一入口。该入口只允许
  `GET`/`HEAD`，代理 strip `/oss/`，并把公共请求 Host 原样转发给 SeaweedFS；上传、
  删除等写操作始终由后端通过内部客户端完成。
- Teacher、Assistant 和 Admin 前端 Nginx 不再各自维护 `/oss/` 代理。
- User Web 启动时从 `conf/nginx.conf` 挂载完整 Nginx 配置。SeaweedFS 上游地址由部署人员显式维护，不在启动脚本中动态读取 Consul或渲染模板。
- 后端继续在启动时读取 Consul。地址变更后允许通过重启相关服务生效。

## Considered Options

- **为 SeaweedFS 单独申请公网域名和证书**：拒绝，现有同域路径可以满足需求。
- **每个 Portal 保留一份 `/oss/` 代理**：拒绝，会产生重复配置和不一致的路由所有权。
- **增加独立的 OSS Nginx 服务**：拒绝，只增加一层固定转发，没有形成额外业务边界。
- **User Web 启动脚本从 Consul 动态生成 Nginx 配置**：拒绝，Shell 逻辑复杂且排障成本高；显式挂载配置更稳定。

## Consequences

- 后端不依赖 Docker DNS；把 `InternalEndpoint` 改为远端 IP 和端口并重启即可切换实际 S3 服务。
- 公网路由迁移还需要同步修改部署目录中的 `conf/nginx.conf`。Consul 和 Nginx 配置承担不同职责，不能只修改其中一处。
- `PublicBaseUrl`、浏览器请求 Host、Nginx strip 规则必须保持一致，否则预签名校验失败。
- SeaweedFS S3 端口通过宿主机端口映射提供，网络访问范围由防火墙或安全组控制。
