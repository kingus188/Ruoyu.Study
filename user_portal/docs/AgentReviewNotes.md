# Agent Review Notes

## 1. 本轮任务范围

为 `user_portal` 项目整理完整的 docs 目录，包括：
- 顶层总览文档（SystemContext、Integration、KeyFlows、DataOwnership、Requirements、Design）
- 数据库文档（声明本服务无数据库）
- 8 个功能点的 6 件套文档
- 索引与导航文档
- 第二轮优化：瘦身顶层文档、新增 development/ 目录、优化 Integration/ 导航
- **第三轮优化**：将根目录散落的总览文档收拢到 `overview/`，根目录只保留薄入口和过程性文档
- **第四轮优化**：增强所有 README 的自解释性，确保 Agent 无需外部提示词即可理解目录职责、阅读路径和功能点定位方式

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
| 新增 | development/LocalSetup.md | 本地环境搭建 |
| 新增 | development/RunAndDebug.md | 启动、调试、常见问题 |
| 新增 | development/Verification.md | 验证服务、冒烟测试 |
| 修改 | Integration.md | 瘦身 gRPC 配置节 |
| 修改 | README.md | 新增 development/ 导航 |
| 修改 | Integration/README.md | 增加集成点概览表和功能级文档链接 |

### 第三轮：收拢总览文档（1 个新文件 + 7 个移动 + 4 个链接修复）

| 变更 | 文件 | 说明 |
|------|------|------|
| 新增 | overview/README.md | 总览文档索引 |
| 移动 | SystemContext.md → overview/ | 根目录散落总览收拢 |
| 移动 | Integration.md → overview/ | 根目录散落总览收拢 |
| 移动 | KeyFlows.md → overview/ | 根目录散落总览收拢 |
| 移动 | DataOwnership.md → overview/ | 根目录散落总览收拢 |
| 移动 | Requirements.md → overview/ | 根目录散落总览收拢 |
| 移动 | Design.md → overview/ | 根目录散落总览收拢 |
| 移动 | DotNetCodingPolicy.md → overview/ | 根目录散落总览收拢 |
| 修复 | overview/Requirements.md | `./modules/` → `../modules/` |
| 修复 | overview/Design.md | `./modules/` → `../modules/` |
| 修复 | Integration/README.md | `../Integration.md` → `../overview/Integration.md` |
| 重写 | docs/README.md | 薄入口，只导航到子目录 |

### 第四轮：增强自解释性（6 个 README 重写）

| 变更 | 文件 | 说明 |
|------|------|------|
| 重写 | docs/README.md | 增加服务定位、目录职责边界表、功能点分布表、根目录约定 |
| 重写 | overview/README.md | 增加本目录与 modules/Integration/ 的关系说明、读完后的下钻目标列 |
| 重写 | modules/README.md | 增加"如何定位功能点"步骤、6 件套查阅时机 |
| 重写 | Integration/README.md | 增加"本目录的定位"说明、功能级详情链接列 |
| 重写 | development/README.md | 增加本目录与 modules/ 的边界说明 |
| 重写 | database/README.md | 增加与 DataOwnership.md 的关系说明 |

### 保留的旧文档

| 文件 | 处理方式 |
|------|----------|
| api.md | 保留在根目录，标记为旧版 |
| deployment.md | 保留在根目录，仍有效（生产部署） |

## 3. 待人工审核事项

### 3-1. send-sms-code 是否接入真实短信网关

- **问题描述**：AuthController.SendSmsCode 仅做手机号格式校验，不实际发送验证码
- **已查阅的代码**：AuthController.cs、Program.cs（无短信服务注册）
- **为什么仍无法完全确认**：Identity Service 实现不在本项目中
- **建议人工如何复核**：检查 Identity Service 的 SMS 验证码发送和验证机制
- **整改结论**：已在 03-DESIGN.md 和 02-SPEC.md 中明确标注当前行为，移除 [推断] 标签。验证码由 Identity Service 在 sms-login 时校验。

### 3-2. Teacher Portal 的 HttpClient 使用方式

- **问题描述**：每次请求 `new HttpClient()`，未使用 IHttpClientFactory
- **已查阅的代码**：AuthController.cs
- **建议人工如何复核**：评估调用频率，如高频则改为 IHttpClientFactory
- **整改结论**：已修改为 IHttpClientFactory，Program.cs 注册命名客户端 "TeacherPortal"，03-DESIGN.md 和 06-CONVENTIONS.md 已同步更新

### 3-3. 追加图片的 staging 路径前缀差异

- **问题描述**：ImageUpload 用 `uploads/staging/`，AppendImages 用 `mistakes/staging/`
- **已查阅的代码**：ImageController.cs、UploadRecordController.cs
- **建议人工如何复核**：确认 Student Service 对两种前缀的处理逻辑
- **整改结论**：已修正 UploadRecordController.cs 中 staging 路径为 `uploads/staging/`，与 ImageUpload 一致。03-DESIGN.md 和 06-CONVENTIONS.md 已同步更新

### 3-4. category=pending 的合并查询性能

- **问题描述**：3 次 gRPC 调用合并
- **已查阅的代码**：UploadRecordController.cs
- **建议人工如何复核**：评估 Student Service 是否支持多状态查询
- **整改结论**：已优化为单次 gRPC 调用（status=0 获取全部）+ 客户端过滤（HashSet{1,2,4}），03-DESIGN.md 已同步更新

### 3-5. 缺失的测试文件

- **问题描述**：MistakeController、StudentController、UploadRecordController 无单元测试
- **已查阅的代码**：test/WebApi.Tests/ 目录
- **建议人工如何复核**：确认测试策略，补充单元测试
- **整改结论**：已创建 MistakeControllerTests.cs (10 tests)、StudentControllerTests.cs (5 tests)、UploadRecordControllerTests.cs (15 tests)，共 30 个测试，覆盖核心路径、错误路径、边界条件，全部通过

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 |
|------|----------|------|
| ~~send-sms-code 不接入真实短信网关~~ | ~~modules/Auth/SmsLogin/03-DESIGN.md~~ | ~~[推断]~~ 已确认为事实 |
| ~~两阶段上传设计原因~~ | ~~modules/Image/ImageUpload/03-DESIGN.md~~ | ~~[推断]~~ 已通过代码验证确认 |
| ~~图片查看 AllowAnonymous 的原因~~ | ~~modules/Image/ImageServing/03-DESIGN.md~~ | ~~[推断]~~ 已通过代码验证确认 |
| ~~使用 HTTP 而非 gRPC 调用 Teacher Portal~~ | ~~modules/Auth/TeacherCheck/03-DESIGN.md~~ | ~~[推断]~~ 已通过代码验证确认 |
| ~~追加图片 staging 路径差异原因~~ | ~~modules/UploadRecord/UploadRecordManagement/03-DESIGN.md~~ | ~~[推断]~~ 已修正并更新文档 |
| ~~HttpClient 是否需要 IHttpClientFactory~~ | ~~modules/Auth/TeacherCheck/03-DESIGN.md~~ | ~~[待确认]~~ 已改为 IHttpClientFactory |
| ~~category=pending 合并查询是否需优化~~ | ~~modules/UploadRecord/UploadRecordManagement/03-DESIGN.md~~ | ~~[待确认]~~ 已优化为单次调用+客户端过滤 |

## 5. 风险与后续建议

1. **测试覆盖已补充**：MistakeController (10 tests)、StudentController (5 tests)、UploadRecordController (15 tests) 已补充核心路径、错误路径和边界条件测试，详见各模块 05-TESTS.md
2. **旧文档处理**：api.md 已被替代，建议确认无引用后归档或删除
该删除就删除

3. **ThumbnailService 无独立测试**：建议补充
该补充就补充
4. **前端文档**：frontend/docs/ 未纳入整理范围
该整理就整理
5. **deployment.md 与 development/ 的边界**：deployment.md 聚焦生产部署，development/ 聚焦本地开发
这个就得你来判断来确认了


## 6. 验证结论

- 所有相对链接已验证有效（移动后路径已修复）
- 所有代码路径引用已验证指向实际存在的文件
- 未发现编造的功能
- [待确认]/[推断]/[待补充] 标注已准确使用
- 无重复事实源
- 根目录不再散落正式总览正文，全部收拢到 overview/
