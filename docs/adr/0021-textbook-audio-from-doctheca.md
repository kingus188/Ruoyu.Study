# ADR 0021: 教材录音改由 Doctheca 提供

- 状态：Accepted
- 日期：2026-10-23
- 修订：[ADR-0012](./0012-extract-doctheca.md) 中"本仓库无 Doctheca 入站消费方"的前提；[ADR-0004](./0004-extract-lexarbor.md) 之后 Lexarbor 拥有教材录音的描述

## 背景

学生端"教材录音"原由 Lexarbor 提供：Student 读取 Lexarbor 公共 API 的书本/单元/音轨目录，Lexarbor 返回 S3 公网预签名直链，浏览器直接从对象存储播放，Student 与 User Portal 不经手音频字节。Lexarbor 已在 [Lexarbor#323](https://github.com/philfanzhou/Lexarbor/pull/323) 删除教材录音，原接口不再存在。

教材录音现由 Doctheca 管理：管理员把官方录音按教材结构（例如 Unit > Section）导入并挂到结构节点上。Doctheca 的内部只读 API（默认关闭、匿名、仅限内网）提供文档目录、当前结构树和节点录音，播放链接是 Doctheca 自己的限时代理地址 `{PathBase}/internal/v1/structure-nodes/{nodeId}/audio/{audioId}/content?token=...`（[Doctheca#101](https://github.com/philfanzhou/Doctheca/issues/101)），明确不返回 S3 预签名地址。浏览器无法访问该内网地址。

学生只需只读浏览"有录音的文档"并自选课文收听；目录不再依附词库书本/单元。Doctheca 现有目录与结构树不带录音信息，已由 [Doctheca#122](https://github.com/philfanzhou/Doctheca/issues/122) 补充 `hasAudio` 过滤和 `audioCount` 字段。

## 决策

**沿用单词发音的链路。** 与 Lexarbor 单词发音相同：User Portal BFF 负责登录与学生关联校验，Student 是唯一的上游适配层，通过内网匿名调用 Doctheca；播放链接只在点击播放时获取、过期后重新获取，不落库、不写日志、不缓存。

**目录契约。** Student 与 User Portal 在 `/api/textbook-audio` 下提供只读路由：有录音的文档列表（Student 拉完 Doctheca 全部分页后按标题排序）、剪掉无录音分支的结构树、节点录音元数据（不含链接）、单条录音的播放链接。旧的 `books/{bookId}/units/{unitId}/tracks` 路由随 Lexarbor 接口一并删除。

**字节转发。** 这是和单词发音唯一的差异，由 Doctheca 的设计决定。Student 从 Doctheca 链接中只取出 token（严格校验路径必须与请求的节点、录音一致），把链接改写为 `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/content?token=...`。Student 与 User Portal 在同一路径提供字节转发，User Portal 的这一路由是匿名的，因为媒体元素无法携带 Portal bearer；授权已在签发播放链接时完成，Doctheca token 本身是限时能力，Doctheca 在每次字节请求时重新校验有效期和节点归属。转发只透传单个合法的 `Range`，只接受 Doctheca 允许的音频类型，开始传输后出错则中断连接，不追加 JSON。

**配置与日志。** Student 新增 `Doctheca:BaseUrl`（空值表示未配置，路由返回 503）。带 token 的字节请求使用移除了日志的 HttpClient；框架请求诊断日志须保持 Warning 及以上，反向代理访问日志不得记录 `/api/textbook-audio/*/content` 的 query。

## 后果

- 本仓库成为 Doctheca 内部 API 的消费方；Doctheca 须只允许内网访问 `/internal/*`。User Portal 与 Student 不直接访问对象存储。（更新：Doctheca#127 已删除 `InternalApi:Enabled` 与 `DocumentAudio:Enabled` 两个开关，内部 API 始终开启，内部 S3 配置完整即可使用音频；Doctheca#128 起支持无正文、仅有结构的书籍导入音频。两者均已在 Doctheca v0.1.2 发布。）
- 字节经 User Portal → Student → Doctheca 两跳转发；Doctheca 每次请求都会把整个对象缓冲到临时文件后再切 Range，Safari 的多次 Range 请求会放大内网流量。当前用户规模可以接受，真机验收时再评估。
- Doctheca token 只在单个进程内有效，重启即失效，也不能跨实例共享；链接默认 300 秒过期（`DocumentAudio:PlaybackLinkSeconds`，测试环境建议 1800）。浏览器按既有规则在过期或网络错误时重新获取链接。
- 前端已迁移：背单词的"教材录音"页签已移除，入口为"日常"页的"听课文"模块，按文档 → 结构树 → 节点录音浏览，播放链接为同源相对路径（见 [User Portal 播放器](../../src/user_portal/docs/modules/TextbookAudio.md#browser-directory-and-player)）。
- 无数据库、迁移或学习数据变化。回滚时恢复上一版镜像即可；但上一版依赖的 Lexarbor 教材录音接口已不存在。
