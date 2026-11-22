# 测试环境 · Emenda 30 页试卷

2026-11-19 在 `192.168.31.5` 原地升级 Emenda 和它的专用 AI Tutor。两者使用原来的模型配置、密钥、持久卷和网络。Portal 的 AI Tutor 容器 ID 与切换前一致。这次部署没有数据库迁移或 Gitee 平台代码交付。

| 服务与入口 | GitHub RC 和源码提交 | 已运行的镜像引用 | linux/amd64 平台摘要 |
|---|---|---|---|
| Emenda，测试机 5007 和 15007 端口 | [v0.1.1-rc.6](https://github.com/philfanzhou/Emenda/releases/tag/v0.1.1-rc.6)，`b6becc61c6b51085520366e2fcbc3456b6609ac0` | `ghcr.io/philfanzhou/emenda@sha256:1e0d3d19f0a2605a63764578f72f3f525a4138181043d63817e14c62c837e8a2` | `sha256:f9ec963cde81a984aa60976f6be893c9aea17887b9900c213099fc1eed865edb` |
| 试卷分析，Docker 内网 `emenda-biztest-tutor:8788` | [v0.1.9-rc.2](https://github.com/kingus188/ai-tutor/releases/tag/v0.1.9-rc.2)，`0b1d9b5590c3ad3729b21314cb4f0ce9a7811606` | `ghcr.io/kingus188/ai-tutor@sha256:8ea309dceb439fd5da63fc8e28f86fc3419c9b211c113afd78d7ba1bae726da0` | `sha256:ffb7ace196e59670d6f8fabd0b77bdc884c6dcf03065874c846333fe215277b3` |

AI Tutor 的应用代码与已合并的 `d124010` 一致。RC 额外修正了发布工作流，测试标签只发布版本镜像。复现配置沿用 `EMENDA_ANALYSIS_KEY`、`QUESTION_INTAKE_MODEL`、`LLM_MODELS`，以及 Emenda 的 `Emenda__Extraction__TutorBaseUrl`、`Emenda__Extraction__TutorApiKey` 和现有 StructaDoc 连接。

## 运行验证

StructaDoc 就绪。新分析器通过真实模型调用，返回的题目区域引用了上传的合成图片，并拒绝了含 31 个不同来源的请求。服务切换后，Emenda 两个端口上的健康、就绪、接口契约、管理页、匿名拒绝、无效密钥拒绝和已配置调用方读取共 20 项检查全部通过。

整卷验收使用独立的合成学生标识和 30 张带页码的 PNG。逐页比对原始字节摘要确认页序，相同来源键重传得到同一个任务；反转页序后重传收到 409，提交第 31 张收到 400。

该任务首次处理成功，耗时 631 秒。预设 29 道题，真实模型提取了 29 题，逐题核对页码和判定全部符合预期，包含 27 道答对、2 道答错。第 29 和 30 页合为同一错题，两张裁图按页序读取，字节摘要均匹配。经审核接口确认该题后，再读取错题记录，审核状态从 1 变为 2。数据库回查仅有一个整卷任务，31 张的请求没有建任务。

验收通过 Emenda HTTP 接口进行，使用测试 Portal 配置的服务调用身份。学生登录和浏览器上传未覆盖。测试机当前 Portal 网关的试卷上传入口仍配置为 136 MiB；要让 30 张、每张 15 MiB 的满额试卷通过该入口，网关需至少允许 451 MiB。这次验收没有对并发满额上传做容量测试。

## 运行记录与回退

测试机 `~/docker/emenda/releases/worksheet-rc6-20261119/` 保存镜像摘要、切换前后容器身份、只读检查、合成试卷脚本和任务回执。该目录限部署账户访问，配置和凭据留在服务器。

原容器 `emenda-before-worksheet-rc6` 和 `emenda-biztest-tutor-before-worksheet-rc6` 已停止并保留。首次切换检查误将镜像自带的版本和提交字段视为业务配置变动，触发了自动回退，两台原服务均恢复。后续检查按新镜像验证这两个字段，逐项核对其余配置后切换成功。
