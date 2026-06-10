# Agent Review Notes

## 1. 本轮任务范围

为 Teacher Portal 项目（`teacher_portal/`）优化 docs 目录结构，基于第二轮更严格的文档规范：
- 保持顶层文档精简，细节下沉到 modules/、Integration/、database/、development/
- 新增 `development/` 目录（本地搭建、启动调试、验证服务）
- 新增 `Integration/` 目录下各外部系统的独立集成文档
- 修正 Requirements.md 中遗漏的 SubjectManagement 条目
- 更新 Design.md 添加配置参考链接
- 更新 README.md 添加开发执行支持导航

## 2. 已完成的文档调整

### 第二轮新增/修改

| 类别 | 文件数 | 说明 |
|------|--------|------|
| development/ | 4 | README、LocalSetup、RunAndDebug、Verification |
| Integration/ 各系统 | 10 | IdentityService(3)、StudentService(3)、MistakeService(3)、OssStorage(1) |
| Integration/README.md | 1 | 更新为索引各系统独立文档 |
| Requirements.md | 1 | 添加 REQ-04b SubjectManagement 条目 |
| Design.md | 1 | 添加配置参考链接 |
| README.md | 1 | 添加开发执行支持导航和阅读建议 |

### 第一轮已创建（保留不变）

| 类别 | 文件数 | 说明 |
|------|--------|------|
| 顶层总览 | 6 | SystemContext、Integration、KeyFlows、DataOwnership、Requirements、Design |
| 数据库 | 5 | database/README、relations、migrations、tables/teacher_accounts、tables/teacher_subjects |
| Auth 域 | 30 | 5 个功能 × 6 件套 |
| Admin 域 | 18 | 3 个功能 × 6 件套 |
| MistakeReview 域 | 42 | 7 个功能 × 6 件套 |
| Student 域 | 6 | 1 个功能 × 6 件套 |
| Image 域 | 6 | 1 个功能 × 6 件套 |
| EnumOptions 域 | 6 | 1 个功能 × 6 件套 |

## 3. 待人工审核事项

### 3.1 SendSmsCode 是否为占位实现

- **编号**：REV-01
- **问题描述**：AuthController.SendSmsCode 方法仅记录日志返回成功，未实际调用短信服务发送验证码
- **已查阅的代码**：backend/Controllers/AuthController.cs — SendSmsCode 方法体只有 `_logger.LogInformation` 和返回成功
- **为什么仍无法完全确认**：可能验证码发送由 Identity Service 在 GetToken 时处理，也可能确实未实现
- **建议人工如何复核**：确认 Identity Service 的 GetToken 接口是否需要先发送验证码，还是直接接受任意 Code

### 3.2 SSO Token 传递方式的 XSS 风险

- **编号**：REV-02
- **问题描述**：SSO 登录通过 HTML 内联 JS 将 Token 写入 localStorage，Token 值直接嵌入 HTML 字符串
- **已查阅的代码**：backend/Controllers/AuthController.cs — Sso 方法返回的 HTML 字符串中包含 `$"localStorage.setItem('teacherAuthToken', '{token}')"` 
- **为什么仍无法完全确认**：Token 由 Identity Service 生成，不确定是否包含特殊字符
- **建议人工如何复核**：评估是否需要对 Token 值进行 HTML 转义，或改用更安全的 Token 传递方式

### 3.3 pending-items 内存分页的性能问题

- **编号**：REV-04
- **问题描述**：MistakeController.PendingItems 先获取全部待审核条目再在内存中分页
- **已查阅的代码**：backend/Controllers/MistakeController.cs — PendingItems 方法先调用 GetPendingReviewUploads，再逐个调用 GetMistakeItemsByUpload，最后在内存中分页
- **为什么仍无法完全确认**：当前数据量可能不大，性能问题尚未暴露
- **建议人工如何复核**：评估数据量增长后的性能影响，考虑在 gRPC 层实现分页

### 3.4 批量审核测试被 Skip

- **编号**：REV-05
- **问题描述**：MistakeControllerTests 中有 6 个测试被标记 Skip = "Needs update for per-item review flow"
- **已查阅的代码**：test/TeacherWebApi.Tests/MistakeControllerTests.cs
- **为什么仍无法完全确认**：测试被 Skip 可能是因为实现逻辑变更后测试未同步更新
- **建议人工如何复核**：更新测试以匹配当前实现，移除 Skip 标记

### 3.5 审核权限校验缺失

- **编号**：REV-06
- **问题描述**：当前任何认证教师都可以审核任何科目的错题，没有校验教师科目与错题科目的匹配
- **已查阅的代码**：backend/Controllers/MistakeController.cs — ReviewItem 和 BatchReview 方法未校验教师科目
- **为什么仍无法完全确认**：可能是设计意图（允许跨科目审核），也可能是遗漏
- **建议人工如何复核**：确认是否需要添加科目权限校验

### 3.6 迁移历史中 AddTeacherSubjectField 迁移

- **编号**：REV-03
- **问题描述**：AddTeacherSubjectField 迁移在 teacher_accounts 表上添加了 subject 整数字段，随后被 AddTeacherSubjectsTable 迁移删除
- **已查阅的代码**：backend/Database/Migrations/20260509110000_AddTeacherSubjectField.cs（添加 subject 列）、20260511000000_AddTeacherSubjectsTable.cs（删除 subject 列，创建 teacher_subjects 表）
- **为什么仍无法完全确认**：已确认迁移内容，但不确定生产环境是否已执行过该过渡迁移
- **建议人工如何复核**：确认生产环境迁移状态，如已执行则无需处理

## 4. 证据不足但已落盘的内容

| 内容 | 位置 | 标注 |
|------|------|------|
| SendSmsCode 为占位实现 | modules/Auth/SmsLogin/03-DESIGN.md | [推断] |
| SSO 使用 HTML+JS 传递 Token 的设计决策 | modules/Auth/SsoLogin/03-DESIGN.md | [推断] |
| 前端路径解析优先使用 Referer | modules/Auth/SsoLogin/03-DESIGN.md | [推断] |

## 5. 风险与后续建议

1. **测试覆盖率低**：18 个功能点中仅 3 个有单元测试（SmsLogin、EnumOptions、MistakeReview/PendingReview+ReviewAction），其余 15 个功能点无测试覆盖。建议优先补充核心流程的测试。

2. **旧文档清理**：`docs/api.md` 和 `docs/database.md` 的内容已整合到新文档结构中，建议确认无遗漏后归档或删除。

3. **gRPC 契约文档缺失**：本服务依赖的 Identity、Student、Mistake 三个 gRPC 服务的 proto 文件不在本项目中，而是在独立的 Contract 包中。Integration/ 下已补充各系统的接口规格，但 proto 文件本身的位置仍需人工补充。

4. **前端文档缺失**：`frontend/` 目录下的 Vue 3 前端代码未包含在文档整理范围内。如需补充，建议单独整理。

5. **配置安全**：`appsettings.json` 中包含 AppId、AppSecret、ApiKey 等敏感信息，建议移至环境变量或 Secret Manager。
