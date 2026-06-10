# Agent Review Notes

## 1. 本轮任务范围

为 `user_portal` 项目整理完整的 docs 目录，包括：
- 顶层总览文档（SystemContext、Integration、KeyFlows、DataOwnership、Requirements、Design）
- 数据库文档（声明本服务无数据库）
- 8 个功能点的 6 件套文档
- 索引与导航文档
- **第二轮优化**：瘦身顶层文档、新增 development/ 目录、优化 Integration/ 导航

## 2. 已完成的文档调整

### 第一轮：新建文档（59 个新文件）

| 类别 | 文件 |
|------|------|
| 顶层总览 | SystemContext.md, Integration.md, KeyFlows.md, DataOwnership.md, Requirements.md, Design.md |
| 数据库 | database/README.md, database/relations.md, database/migrations.md |
| 索引 | README.md（重写）, modules/README.md, Integration/README.md |
| Auth/SmsLogin | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| Auth/TeacherCheck | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| Image/ImageUpload | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| Image/ImageServing | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| Mistake/MistakeManagement | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| Student/DefaultStudent | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| UploadRecord/UploadRecordManagement | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |
| EnumOptions/EnumOptionsQuery | 01-FEATURE.md ~ 06-CONVENTIONS.md（6 个） |

### 第二轮：优化调整（4 个新文件 + 3 个修改）

| 变更 | 文件 | 说明 |
|------|------|------|
| 新增 | development/README.md | 开发执行支持入口 |
| 新增 | development/LocalSetup.md | 本地环境搭建（从 deployment.md 拆出本地部分） |
| 新增 | development/RunAndDebug.md | 启动、调试、常见问题 |
| 新增 | development/Verification.md | 验证服务、冒烟测试 |
| 修改 | Integration.md | 瘦身 gRPC 配置节（详细表格→列表+代码引用） |
| 修改 | README.md | 新增 development/ 导航和阅读建议 |
| 修改 | Integration/README.md | 增加集成点概览表和功能级文档链接 |

### 保留的旧文档

| 文件 | 处理方式 |
|------|----------|
| DotNetCodingPolicy.md | 保留原样，仍有效 |
| api.md | 保留，标记为旧版（已被 modules/ 下的功能文档替代） |
| deployment.md | 保留，仍有效（聚焦生产部署；本地开发信息已拆至 development/） |

## 3. 待人工审核事项

### 3-1. send-sms-code 是否接入真实短信网关

- **问题描述**：AuthController.SendSmsCode 仅做手机号格式校验，不实际发送验证码。SmsLogin 调用 Identity Service 验证，但验证码来源不明。
- **已查阅的代码**：AuthController.cs 的 SendSmsCode 方法（仅返回 success=true）、Program.cs（无短信服务注册）
- **为什么仍无法完全确认**：可能 Identity Service 内部集成了短信网关，但 Identity Service 的实现代码不在本项目中
- **建议人工如何复核**：检查 Identity Service 的实现，确认 SMS 验证码的发送和验证机制

### 3-2. Teacher Portal 的 HttpClient 使用方式

- **问题描述**：AuthController.CheckTeacher 每次请求创建新 `new HttpClient()`，未使用 IHttpClientFactory
- **已查阅的代码**：AuthController.cs 第 223 行 `using var httpClient = new HttpClient()`
- **为什么仍无法完全确认**：该接口调用频率可能很低（仅在登录后检查一次），性能影响可能可忽略
- **建议人工如何复核**：评估调用频率，如高频则改为 IHttpClientFactory

### 3-3. 追加图片的 staging 路径前缀差异

- **问题描述**：ImageUpload 使用 `uploads/staging/{partId}/upload.jpg`，AppendImages 使用 `mistakes/staging/{partId}/upload.jpg`，路径前缀不同
- **已查阅的代码**：ImageController.cs 第 60 行、UploadRecordController.cs 第 456 行
- **为什么仍无法完全确认**：可能是设计意图（追加的图片来自不同流程），也可能是遗漏
- **建议人工如何复核**：确认 Student Service 对 staging 路径前缀的处理逻辑，验证两种前缀都能被正确处理

### 3-4. category=pending 的合并查询性能

- **问题描述**：UploadRecordController.UploadRecordList 在 category=pending 时分别查询 status=1,2,4 三次 gRPC 调用后合并
- **已查阅的代码**：UploadRecordController.cs 第 143-189 行
- **为什么仍无法完全确认**：当前每页最多 50 条，3 次调用可能可接受；但数据量增长后可能成为瓶颈
- **建议人工如何复核**：评估 Student Service 是否支持多状态查询，考虑优化为单次调用

### 3-5. 缺失的测试文件

- **问题描述**：MistakeControllerTests.cs、StudentControllerTests.cs、UploadRecordControllerTests.cs 不存在
- **已查阅的代码**：test/WebApi.Tests/ 目录下仅有 AuthControllerTests.cs、ImageControllerTests.cs、EnumOptionsControllerTests.cs
- **为什么仍无法完全确认**：可能是尚未编写，也可能是故意不写（依赖集成测试）
- **建议人工如何复核**：确认测试策略，补充单元测试

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 |
|------|----------|------|
| send-sms-code 不接入真实短信网关 | Auth/SmsLogin/03-DESIGN.md | [推断] |
| 两阶段上传设计原因（避免大文件 gRPC 传输） | Image/ImageUpload/03-DESIGN.md | [推断] |
| 图片查看 AllowAnonymous 的原因 | Image/ImageServing/03-DESIGN.md | [推断] |
| 使用 HTTP 而非 gRPC 调用 Teacher Portal 的原因 | Auth/TeacherCheck/03-DESIGN.md | [推断] |
| 追加图片 staging 路径前缀差异的原因 | UploadRecord/UploadRecordManagement/03-DESIGN.md | [推断] |
| HttpClient 是否需要 IHttpClientFactory | Auth/TeacherCheck/03-DESIGN.md | [待确认] |
| category=pending 合并查询是否需要优化 | UploadRecord/UploadRecordManagement/03-DESIGN.md | [待确认] |

## 5. 风险与后续建议

1. **测试覆盖不足**：3 个 Controller（Mistake、Student、UploadRecord）完全没有单元测试，建议优先补充
2. **旧文档处理**：api.md 已被 modules/ 下的功能文档替代，建议确认无引用后归档或删除
3. **Integration/ 目录**：当前仅包含 README.md 作为导航索引，详细集成信息集中在顶层 Integration.md 和各功能点 03-DESIGN.md 中，避免重复维护
4. **ThumbnailService 无独立测试**：缩略图生成逻辑较复杂（缓存、尺寸判断、ImageSharp 处理），建议补充独立单元测试
5. **前端文档**：frontend/docs/ 下的文档未纳入本次整理范围，建议后续统一规划
6. **deployment.md 与 development/ 的边界**：deployment.md 聚焦生产部署（Docker、Nginx、环境变量），development/ 聚焦本地开发（搭建、调试、验证），两者不重复

## 6. 验证结论

- 所有相对链接已验证有效
- 所有代码路径引用已验证指向实际存在的文件
- 未发现编造的功能
- [待确认]/[推断]/[待补充] 标注已准确使用
- 无重复事实源（数据库事实在 database/，集成事实在 Integration.md，功能细节在 modules/）
- 04-TASKS.md 和 05-TESTS.md 中无空泛占位词
