# 功能域索引

本目录按业务域和功能点组织 User Portal 的内部业务能力文档。

## 如何定位功能点

1. 在下表中按业务域找到目标功能点
2. 点击入口链接进入 `01-FEATURE.md`，获取功能概述和验收条件
3. 根据需要继续阅读同目录下的 02-06 文档（需求规格、设计、任务、测试、约定）

## 业务域列表

| 业务域 | 功能点 | 核心用户故事 | 入口 |
|--------|--------|-------------|------|
| Auth | 短信登录 (SmsLogin) | 学生通过短信验证码登录 | [01-FEATURE.md](./Auth/SmsLogin/01-FEATURE.md) |
| Auth | 教师身份检查 (TeacherCheck) | 检查用户是否为教师 | [01-FEATURE.md](./Auth/TeacherCheck/01-FEATURE.md) |
| Image | 图片上传 (ImageUpload) | 上传错题图片（两阶段） | [01-FEATURE.md](./Image/ImageUpload/01-FEATURE.md) |
| Image | 图片查看与缩略图 (ImageServing) | 按尺寸获取图片和缩略图 | [01-FEATURE.md](./Image/ImageServing/01-FEATURE.md) |
| Mistake | 错题管理 (MistakeManagement) | 查看和管理错题 | [01-FEATURE.md](./Mistake/MistakeManagement/01-FEATURE.md) |
| Student | 设置默认学生 (DefaultStudent) | 设置默认学生身份 | [01-FEATURE.md](./Student/DefaultStudent/01-FEATURE.md) |
| UploadRecord | 上传记录管理 (UploadRecordManagement) | 管理上传记录 | [01-FEATURE.md](./UploadRecord/UploadRecordManagement/01-FEATURE.md) |
| EnumOptions | 枚举选项查询 (EnumOptionsQuery) | 获取枚举选项 | [01-FEATURE.md](./EnumOptions/EnumOptionsQuery/01-FEATURE.md) |

## 每个功能点的文档结构（6 件套）

| 文件 | 用途 | 何时查阅 |
|------|------|----------|
| 01-FEATURE.md | 功能概述、用户故事、验收条件摘要 | 了解功能范围 |
| 02-SPEC.md | 详细需求规格、Given-When-Then 验收标准 | 编写测试或确认行为 |
| 03-DESIGN.md | 文件结构、接口签名、数据流、设计决策 | 修改代码或联调 |
| 04-TASKS.md | 任务清单（JSON 格式） | 确认开发状态 |
| 05-TESTS.md | 测试计划（Given-When-Then） | 补充测试 |
| 06-CONVENTIONS.md | 命名约定、日志规范、错误消息模板 | 遵循编码规范 |
