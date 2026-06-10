# 开发执行支持

> 本目录承载跨模块的开发执行信息：本地启动、配置参考、验证方法。
> 功能点级别的开发信息（如某个 RPC 的调试方法）优先写在对应 feature 的 6 件套中，不在此重复。

## 文档清单

| 文档 | 用途 |
|------|------|
| [LocalSetup.md](./LocalSetup.md) | 本地环境搭建、依赖安装、首次启动 |
| [Configuration.md](./Configuration.md) | 配置项参考（appsettings.json、环境变量） |
| [Verification.md](./Verification.md) | 服务启动后的验证方法（健康检查、gRPC 调用、JWT 验证） |

## 阅读顺序

1. 先按 [LocalSetup.md](./LocalSetup.md) 搭建环境并启动服务
2. 遇到配置问题时查 [Configuration.md](./Configuration.md)
3. 启动后按 [Verification.md](./Verification.md) 验证服务是否正常
