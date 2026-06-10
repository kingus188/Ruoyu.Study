# User Portal 文档

User Portal 是面向学生用户的 BFF（Backend for Frontend）服务，为 Vue 3 前端提供统一 REST API，代理到下游 Identity / Student / Mistake 三个 gRPC 微服务。本服务不拥有数据库，不做业务决策，仅负责请求路由、格式转换和横切处理（认证、缩略图、枚举映射）。

## 阅读路径

**首次进入的 Agent 或开发者，按以下顺序阅读：**

1. [overview/](./overview/README.md) — 建立全局认知（服务定位、上下游、架构、需求）
2. 根据任务目标进入对应专题目录：
   - 开发/调试/验证 → [development/](./development/README.md)
   - 查某个功能的实现/需求/测试 → [modules/](./modules/README.md)
   - 查外部系统交互 → [Integration/](./Integration/README.md)
   - 查数据归属 → [database/](./database/README.md)
3. 遗留问题复核 → [AgentReviewNotes.md](./AgentReviewNotes.md)

## 目录职责

| 目录 | 负责什么 | 不负责什么 |
|------|----------|-----------|
| [overview/](./overview/README.md) | 服务级总览：定位、架构、集成矩阵、关键流程、需求摘要、设计摘要、代码规范 | 功能点实现细节、接口签名、测试计划、运行手册 |
| [modules/](./modules/README.md) | 8 个功能点的 6 件套（需求→设计→任务→测试→约定） | 跨功能点的横向总括、外部系统集成 |
| [Integration/](./Integration/README.md) | 外部系统交互索引，指向 overview/Integration.md 和各功能点 03-DESIGN.md | 不重复维护集成矩阵 |
| [database/](./database/README.md) | 数据库唯一事实源（本服务无数据库，声明数据归属） | 不维护下游服务的表结构 |
| [development/](./development/README.md) | 本地搭建、启动调试、验证冒烟 | 生产部署（见 deployment.md） |

## 功能点分布

本服务 8 个功能点分布在 `modules/` 下的 6 个业务域中：

| 业务域 | 功能点 | 入口 |
|--------|--------|------|
| Auth | 短信登录 (SmsLogin) | [01-FEATURE.md](./modules/Auth/SmsLogin/01-FEATURE.md) |
| Auth | 教师身份检查 (TeacherCheck) | [01-FEATURE.md](./modules/Auth/TeacherCheck/01-FEATURE.md) |
| Image | 图片上传 (ImageUpload) | [01-FEATURE.md](./modules/Image/ImageUpload/01-FEATURE.md) |
| Image | 图片查看与缩略图 (ImageServing) | [01-FEATURE.md](./modules/Image/ImageServing/01-FEATURE.md) |
| Mistake | 错题管理 (MistakeManagement) | [01-FEATURE.md](./modules/Mistake/MistakeManagement/01-FEATURE.md) |
| Student | 设置默认学生 (DefaultStudent) | [01-FEATURE.md](./modules/Student/DefaultStudent/01-FEATURE.md) |
| UploadRecord | 上传记录管理 (UploadRecordManagement) | [01-FEATURE.md](./modules/UploadRecord/UploadRecordManagement/01-FEATURE.md) |
| EnumOptions | 枚举选项查询 (EnumOptionsQuery) | [01-FEATURE.md](./modules/EnumOptions/EnumOptionsQuery/01-FEATURE.md) |

## 根目录约定

`docs/` 根目录不放正式总览正文。长期维护的服务级总览文档统一在 `overview/` 中；本目录只保留入口 `README.md`、审阅记录 `AgentReviewNotes.md`、旧文档和各子目录。

## 旧文档

| 文档 | 说明 |
|------|------|
| [api.md](./api.md) | 旧版 REST API 文档（已被 modules/ 下的功能文档替代） |
| [deployment.md](./deployment.md) | 生产部署说明（仍有效） |
