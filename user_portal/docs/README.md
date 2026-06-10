# User Portal 文档地图

## 阅读建议

- **第一次接触**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位，再读 [Design.md](./Design.md) 了解架构
- **查接口**：直接看 [Integration.md](./Integration.md) 的集成总表
- **查功能**：从 [modules/README.md](./modules/README.md) 找到对应功能点，进入 6 件套
- **查数据**：本服务不拥有数据库，见 [database/README.md](./database/README.md)
- **查流程**：看 [KeyFlows.md](./KeyFlows.md) 的 ASCII 时序图
- **查规范**：看 [DotNetCodingPolicy.md](./DotNetCodingPolicy.md)
- **搭环境/调试**：看 [development/](./development/README.md)

## 顶层总览

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、服务边界 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [Requirements.md](./Requirements.md) | 服务级需求摘要 |
| [Design.md](./Design.md) | 服务级架构概述、技术栈、分层说明 |

## 统一事实源

| 文档 | 事实源类型 |
|------|-----------|
| [database/README.md](./database/README.md) | 数据库结构（本服务无数据库） |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | 代码规范 |

## 开发执行支持

| 文档 | 用途 |
|------|------|
| [development/LocalSetup.md](./development/LocalSetup.md) | 本地环境搭建 |
| [development/RunAndDebug.md](./development/RunAndDebug.md) | 启动、调试、常见问题 |
| [development/Verification.md](./development/Verification.md) | 验证服务、冒烟测试 |

## 内部业务能力

| 业务域 | 功能点 | 入口 |
|--------|--------|------|
| Auth | 短信登录 | [SmsLogin/01-FEATURE.md](./modules/Auth/SmsLogin/01-FEATURE.md) |
| Auth | 教师身份检查 | [TeacherCheck/01-FEATURE.md](./modules/Auth/TeacherCheck/01-FEATURE.md) |
| Image | 图片上传 | [ImageUpload/01-FEATURE.md](./modules/Image/ImageUpload/01-FEATURE.md) |
| Image | 图片查看与缩略图 | [ImageServing/01-FEATURE.md](./modules/Image/ImageServing/01-FEATURE.md) |
| Mistake | 错题管理 | [MistakeManagement/01-FEATURE.md](./modules/Mistake/MistakeManagement/01-FEATURE.md) |
| Student | 设置默认学生 | [DefaultStudent/01-FEATURE.md](./modules/Student/DefaultStudent/01-FEATURE.md) |
| UploadRecord | 上传记录管理 | [UploadRecordManagement/01-FEATURE.md](./modules/UploadRecord/UploadRecordManagement/01-FEATURE.md) |
| EnumOptions | 枚举选项查询 | [EnumOptionsQuery/01-FEATURE.md](./modules/EnumOptions/EnumOptionsQuery/01-FEATURE.md) |

## 外部系统交互

| 文档 | 用途 |
|------|------|
| [Integration/README.md](./Integration/README.md) | 外部系统集成索引 |

## 审阅记录

| 文档 | 用途 |
|------|------|
| [AgentReviewNotes.md](./AgentReviewNotes.md) | 本轮文档整理的审阅记录与遗留问题 |

## 旧文档

以下为整理前的旧文档，保留供参考：

| 文档 | 说明 |
|------|------|
| [api.md](./api.md) | 旧版 REST API 文档（已被 modules/ 下的功能文档替代） |
| [deployment.md](./deployment.md) | 部署说明（仍有效） |
