# 功能域索引

本目录按业务域和功能点组织 User Portal 的内部业务能力文档。

## 业务域列表

| 业务域 | 功能点 | 核心用户故事 |
|--------|--------|-------------|
| Auth | [SmsLogin](./Auth/SmsLogin/01-FEATURE.md) | 学生通过短信验证码登录 |
| Auth | [TeacherCheck](./Auth/TeacherCheck/01-FEATURE.md) | 检查用户是否为教师 |
| Image | [ImageUpload](./Image/ImageUpload/01-FEATURE.md) | 上传错题图片（两阶段） |
| Image | [ImageServing](./Image/ImageServing/01-FEATURE.md) | 按尺寸获取图片和缩略图 |
| Mistake | [MistakeManagement](./Mistake/MistakeManagement/01-FEATURE.md) | 查看和管理错题 |
| Student | [DefaultStudent](./Student/DefaultStudent/01-FEATURE.md) | 设置默认学生身份 |
| UploadRecord | [UploadRecordManagement](./UploadRecord/UploadRecordManagement/01-FEATURE.md) | 管理上传记录 |
| EnumOptions | [EnumOptionsQuery](./EnumOptions/EnumOptionsQuery/01-FEATURE.md) | 获取枚举选项 |

## 每个功能点的文档结构

每个功能点包含 6 件套文档：

| 文件 | 用途 |
|------|------|
| 01-FEATURE.md | 功能概述、用户故事、验收条件摘要 |
| 02-SPEC.md | 详细需求规格、Given-When-Then 验收标准 |
| 03-DESIGN.md | 文件结构、接口签名、数据流、设计决策 |
| 04-TASKS.md | 任务清单（JSON 格式） |
| 05-TESTS.md | 测试计划（Given-When-Then） |
| 06-CONVENTIONS.md | 命名约定、日志规范、错误消息模板 |
