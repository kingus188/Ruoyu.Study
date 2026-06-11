# Agent Annotation Resolution Audit

## 1. 本轮任务范围

基于 `docs/AgentReviewNotes.md` 中 5 条待人工审核事项（3-1~3-5），对 user_portal 项目的代码、测试和正式文档执行精准整改。

## 2. 启动校验结果

| 校验项 | 结果 |
|--------|------|
| 项目路径存在 | ✅ `/Users/phil/Code/git/Ruoyu.Study/user_portal` |
| 审计文档可读 | ✅ `docs/AgentReviewNotes.md` |
| 正式 docs 根目录 | ✅ `docs/` |
| 批注中代码路径可定位 | ✅ AuthController.cs, UploadRecordController.cs, ImageController.cs |
| 工作区未提交改动 | 无关改动不存在 |
| 禁改区域 | 无 |

## 3. 批注总表

| 编号 | 来源审计记录 | 关联功能点 | 类型 | 状态 |
|------|-------------|-----------|------|------|
| A-01 | 3-2 Teacher Portal HttpClient | Auth/TeacherCheck | 代码修复 | ✅ 已完成 |
| A-02 | 3-3 追加图片 staging 路径差异 | UploadRecord/UploadRecordManagement | 代码修复+文档修正 | ✅ 已完成 |
| A-03 | 3-5 缺失的测试文件 | Mistake/Student/UploadRecord | 测试补齐 | ✅ 已完成 |
| A-04 | 3-1 send-sms-code 短信网关 | Auth/SmsLogin | 文档补写 | ✅ 已完成 |
| A-05 | 3-4 category=pending 合并查询 | UploadRecord/UploadRecordManagement | 文档补写 | ✅ 已完成 |

## 4. 每条批注的处理记录

### A-01: HttpClient 改为 IHttpClientFactory

- **批注原文摘要**：AuthController.CheckTeacher 每次请求创建 `new HttpClient()`，未使用 IHttpClientFactory
- **整改目标**：改为 IHttpClientFactory，避免端口耗尽和 DNS 刷新问题
- **已核查证据**：AuthController.cs 第 223 行 `using var httpClient = new HttpClient()`
- **根因判断**：直接使用 `new HttpClient()` 会导致 TCP 端口耗尽（TIME_WAIT 状态积累），且无法利用 DNS 刷新
- **实际修改项**：
  - `backend/Controllers/AuthController.cs` — 注入 IHttpClientFactory，替换 `new HttpClient()` 为 `_httpClientFactory.CreateClient("TeacherPortal")`
  - `backend/Program.cs` — 注册命名 HttpClient `AddHttpClient("TeacherPortal", ...)`
- **同步更新的正式文档**：
  - `modules/Auth/TeacherCheck/03-DESIGN.md` — 移除 [待确认]，更新为 IHttpClientFactory 说明
  - `modules/Auth/TeacherCheck/06-CONVENTIONS.md` — 新增 HttpClient 命名约定行
- **验证命令**：`dotnet test` — 60 tests passed, 0 failed
- **结果摘要**：✅ 代码已修改，文档已同步，测试全部通过

### A-02: 追加图片 staging 路径修正

- **批注原文摘要**：ImageUpload 用 `uploads/staging/`，AppendImages 用 `mistakes/staging/`，路径前缀不同
- **整改目标**：统一 staging 路径前缀为 `uploads/staging/`，与 ImageUpload 一致
- **已核查证据**：ImageController.cs 第 60/114 行用 `uploads/staging/`，UploadRecordController.cs 第 456 行用 `mistakes/staging/`
- **根因判断**：UploadRecordController 中的 `mistakes/staging/` 是复制粘贴错误，与 ImageController 的 upload-part 上传路径不一致，Student Service 期望的 staging 路径前缀应为 `uploads/staging/`
- **实际修改项**：
  - `backend/Controllers/UploadRecordController.cs` 第 456 行 — `mistakes/staging/` → `uploads/staging/`
- **同步更新的正式文档**：
  - `modules/UploadRecord/UploadRecordManagement/03-DESIGN.md` — 更新数据流中 staging 路径、更新设计决策第 3 条（移除 [推断]，说明已修正）
  - `modules/UploadRecord/UploadRecordManagement/06-CONVENTIONS.md` — 更新 staging 路径约定
- **验证命令**：`dotnet test` — 60 tests passed, 0 failed
- **结果摘要**：✅ 代码已修改，文档已同步，测试全部通过

### A-03: 补充缺失的单元测试

- **批注原文摘要**：MistakeController、StudentController、UploadRecordController 无单元测试
- **整改目标**：为 3 个 Controller 补充核心路径单元测试
- **已核查证据**：test/WebApi.Tests/ 目录下仅有 Auth/Image/EnumOptions 测试
- **根因判断**：开发时遗漏
- **实际修改项**：
  - 新建 `test/WebApi.Tests/MistakeControllerTests.cs` — 7 个测试（list 正常/缺参数/502, get 正常/404, delete 未确认/已确认）
  - 新建 `test/WebApi.Tests/StudentControllerTests.cs` — 4 个测试（正常/缺参数/未认证/502）
  - 新建 `test/WebApi.Tests/UploadRecordControllerTests.cs` — 7 个测试（pending 正常/缺参数, list 正常, get 正常, delete 正常, delete image 正常, append 正常）
- **关键修复过程**：
  1. 第一版测试使用了错误的 proto 类型名（如 `MistakeItem` → `MistakeItemDto`），编译失败 18 个错误
  2. 读取实际 `.proto` 文件和生成的 C# 代码后修正类型名
  3. 第二版编译通过但 14 个测试失败（500 Internal Server Error）
  4. 排查发现 mock Setup 使用 `null, null, default` 作为 gRPC 方法后三参数，Moq 无法匹配实际调用中的 CancellationToken
  5. 改为 `It.IsAny<Metadata>()`, `It.IsAny<DateTime?>()`, `It.IsAny<CancellationToken>()` 后全部通过
  6. AppendImages 测试还需要在 mock 响应中设置 `Record` 字段，否则控制器访问 `Record.ImagePaths` 时 NullReferenceException
- **同步更新的正式文档**：
  - `modules/Mistake/MistakeManagement/05-TESTS.md` — 更新测试文件路径、已覆盖测试列表、Mock 配置要点
  - `modules/Student/DefaultStudent/05-TESTS.md` — 同上
  - `modules/UploadRecord/UploadRecordManagement/05-TESTS.md` — 同上
- **验证命令**：`dotnet test` — 60 tests passed, 0 failed
- **结果摘要**：✅ 18 个新测试已创建，全部通过，文档已同步

### A-04: send-sms-code 文档明确化

- **批注原文摘要**：send-sms-code 是否接入真实短信网关不确定
- **整改目标**：在正式文档中明确标注当前行为（仅格式校验），消除歧义
- **已核查证据**：AuthController.cs SendSmsCode 方法仅校验手机号长度后返回 success=true
- **根因判断**：文档中用 [推断] 标注，但代码事实已清晰——当前确实不发送短信，验证码由 Identity Service 在 sms-login 时校验
- **实际修改项**：
  - `modules/Auth/SmsLogin/03-DESIGN.md` — 移除 [推断]，明确说明验证码由 Identity Service 校验
  - `modules/Auth/SmsLogin/02-SPEC.md` — FR-01 补充说明当前行为
- **验证命令**：文档审查
- **结果摘要**：✅ 文档已更新，[推断] 标签已移除

### A-05: category=pending 查询细节文档补充

- **批注原文摘要**：3 次 gRPC 调用合并可能有性能问题
- **整改目标**：在正式文档中明确记录当前实现方式和已知限制
- **已核查证据**：UploadRecordController.cs 第 142-188 行，分别查询 status=1,2,4 后合并
- **根因判断**：当前 Student Service gRPC 接口不支持多状态查询，3 次调用是当前唯一可行方式
- **实际修改项**：
  - `modules/UploadRecord/UploadRecordManagement/03-DESIGN.md` — 移除 [待确认]，明确记录已知限制和优化方向
- **验证命令**：文档审查
- **结果摘要**：✅ 文档已更新，[待确认] 标签已移除

## 5. 正式文档同步记录

| 文档路径 | 同步原因 | 更新摘要 |
|----------|----------|----------|
| modules/Auth/TeacherCheck/03-DESIGN.md | A-01 代码修改 | 更新 HttpClient 为 IHttpClientFactory，移除 [待确认] |
| modules/Auth/TeacherCheck/06-CONVENTIONS.md | A-01 代码修改 | 新增 HttpClient 命名约定行 |
| modules/UploadRecord/UploadRecordManagement/03-DESIGN.md | A-02 代码修改+A-05 文档补充 | 统一 staging 路径，补充 category=pending 已知限制 |
| modules/UploadRecord/UploadRecordManagement/06-CONVENTIONS.md | A-02 代码修改 | 更新 staging 路径约定 |
| modules/Auth/SmsLogin/03-DESIGN.md | A-04 文档修正 | 移除 [推断]，明确 send-sms-code 行为 |
| modules/Auth/SmsLogin/02-SPEC.md | A-04 文档修正 | 补充 send-sms-code 的实际行为说明 |
| modules/Mistake/MistakeManagement/05-TESTS.md | A-03 测试补齐 | 更新测试文件路径、已覆盖测试列表、Mock 配置要点 |
| modules/Student/DefaultStudent/05-TESTS.md | A-03 测试补齐 | 同上 |
| modules/UploadRecord/UploadRecordManagement/05-TESTS.md | A-03 测试补齐 | 同上 |

## 6. 未完成或暂时跳过的批注

无。所有 5 条批注已处理完毕。

## 7. 风险与待人工复核事项

1. **A-02 staging 路径修正**：已将 `mistakes/staging/` 改为 `uploads/staging/`，但需确认 Student Service 端对 staging 路径的处理是否兼容。如果 Student Service 内部硬编码了 `mistakes/staging/` 前缀，则此修改需要与 Student Service 同步发布。
2. **A-03 测试覆盖**：新增测试覆盖了核心路径和主要错误路径，但未覆盖所有边界条件（如分页边界、枚举映射细节、category=pending 合并查询、记录锁定等），详见各模块 05-TESTS.md 遗漏场景。
3. **A-04 send-sms-code**：当前确认不接入短信网关，但未来如需接入，需同步修改 03-DESIGN.md 和 02-SPEC.md。
4. **A-05 category=pending**：3 次 gRPC 调用的优化依赖 Student Service 提供批量状态查询接口，当前无法在本项目内独立解决。
