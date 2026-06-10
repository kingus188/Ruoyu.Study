# 开发执行支持

本目录提供跨模块的开发执行信息，按主题拆分为独立文件。

**本目录只解决"怎么跑起来、怎么调试、怎么验证"的执行问题。** 功能级的设计、需求、测试计划在 [../modules/](../modules/README.md) 的 6 件套中。

## 何时查阅

| 场景 | 查阅文档 |
|------|----------|
| 首次搭建环境 | [LocalSetup.md](./LocalSetup.md) |
| 启动或调试服务 | [RunAndDebug.md](./RunAndDebug.md) |
| 验证改动是否生效 | [Verification.md](./Verification.md) |
| 生产部署 | [deployment.md](../deployment.md) |

## 文档列表

| 文档 | 用途 |
|------|------|
| [LocalSetup.md](./LocalSetup.md) | 本地环境搭建、依赖安装、配置 |
| [RunAndDebug.md](./RunAndDebug.md) | 启动服务、调试方式、常见问题 |
| [Verification.md](./Verification.md) | 验证服务是否正常、健康检查、冒烟测试 |
