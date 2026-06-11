# Agent Review Notes

## 1. 本轮任务范围

为 Teacher Portal 项目（`teacher_portal/`）优化 docs 目录结构，基于第四轮规范：
- 提升文档自解释性：各级 README 必须让 Agent 仅通过该文件就能知道目录职责、定位方式、下一步去哪
- 清理根目录旧文件（api.md、database.md、deployment.md）→ 移入 `temp/`
- 创建 `temp/README.md` 说明归档文件
- 改进各级 README 的"读完后的下一步"导航

## 2. 已完成的文档调整

### 第四轮修改

| 文件 | 操作 | 说明 |
|------|------|------|
| docs/README.md | 重写 | 添加目录职责表、功能点定位方式、6 件套结构说明 |
| overview/README.md | 重写 | 添加"读完后的下一步"列、明确不替代子目录细节 |
| modules/README.md | 重写 | 添加 6 件套结构说明（何时查看哪个文件）、明确不含外部交互 |
| Integration/README.md | 重写 | 添加明确边界说明（不含内部逻辑、集成总表在 overview/） |
| database/README.md | 重写 | 添加引用方式说明、明确唯一事实源声明 |
| development/README.md | 重写 | 添加"何时查看"列、明确不含功能点级信息 |
| temp/README.md | 新建 | 归档文件索引，标注替代文档位置 |
| temp/api.md | 移入 | 从 docs/ 根目录移入 |
| temp/database.md | 移入 | 从 docs/ 根目录移入 |
| temp/deployment.md | 移入 | 从 docs/ 根目录移入 |

## 3. 待人工审核事项

### 3.1 SendSmsCode 是否为占位实现

- **编号**：REV-01
- **问题描述**：AuthController.SendSmsCode 方法仅记录日志返回成功，未实际调用短信服务发送验证码
- **已查阅的代码**：backend/Controllers/AuthController.cs — SendSmsCode 方法体只有 `_logger.LogInformation` 和返回成功
- **为什么仍无法完全确认**：可能验证码发送由 Identity Service 在 GetToken 时处理，也可能确实未实现
- **建议人工如何复核**：确认 Identity Service 的 GetToken 接口是否需要先发送验证码，还是直接接受任意 Code
占位实现，现在暂时不要修改这里

### 3.2 SSO Token 传递方式的 XSS 风险

- **编号**：REV-02
- **问题描述**：SSO 登录通过 HTML 内联 JS 将 Token 写入 localStorage，Token 值直接嵌入 HTML 字符串
- **已查阅的代码**：backend/Controllers/AuthController.cs — Sso 方法返回的 HTML 字符串中包含 `$"localStorage.setItem('teacherAuthToken', '{token}')"` 
- **为什么仍无法完全确认**：Token 由 Identity Service 生成，不确定是否包含特殊字符
- **建议人工如何复核**：评估是否需要对 Token 值进行 HTML 转义，或改用更安全的 Token 传递方式
需要用更安全和现代的方式来处理

### 3.3 pending-items 内存分页的性能问题

- **编号**：REV-04
- **问题描述**：MistakeController.PendingItems 先获取全部待审核条目再在内存中分页
- **已查阅的代码**：backend/Controllers/MistakeController.cs — PendingItems 方法先调用 GetPendingReviewUploads，再逐个调用 GetMistakeItemsByUpload，最后在内存中分页
- **为什么仍无法完全确认**：当前数据量可能不大，性能问题尚未暴露
- **建议人工如何复核**：评估数据量增长后的性能影响，考虑在 gRPC 层实现分页
需要实现分页

### 3.4 批量审核测试被 Skip

- **编号**：REV-05
- **问题描述**：MistakeControllerTests 中有 6 个测试被标记 Skip = "Needs update for per-item review flow"
- **已查阅的代码**：test/TeacherWebApi.Tests/MistakeControllerTests.cs
- **为什么仍无法完全确认**：测试被 Skip 可能是因为实现逻辑变更后测试未同步更新
- **建议人工如何复核**：更新测试以匹配当前实现，移除 Skip 标记
需要移除 skip 并且修改为可以测试通过

### 3.5 审核权限校验缺失

- **编号**：REV-06
- **问题描述**：当前任何认证教师都可以审核任何科目的错题，没有校验教师科目与错题科目的匹配
- **已查阅的代码**：backend/Controllers/MistakeController.cs — ReviewItem 和 BatchReview 方法未校验教师科目
- **为什么仍无法完全确认**：可能是设计意图（允许跨科目审核），也可能是遗漏
- **建议人工如何复核**：确认是否需要添加科目权限校验
需要添加科目权限校验

## 4. 证据不足但已落盘的内容

| 内容 | 位置 | 标注 |
|------|------|------|
| SendSmsCode 为占位实现 | modules/Auth/SmsLogin/03-DESIGN.md | [推断] |
| SSO 使用 HTML+JS 传递 Token 的设计决策 | modules/Auth/SsoLogin/03-DESIGN.md | [推断] |
| 前端路径解析优先使用 Referer | modules/Auth/SsoLogin/03-DESIGN.md | [推断] |

## 5. 风险与后续建议

1. **测试覆盖率低**：18 个功能点中仅 3 个有单元测试（SmsLogin、EnumOptions、MistakeReview/PendingReview+ReviewAction），其余 15 个功能点无测试覆盖。建议优先补充核心流程的测试。

2. **旧文档已归档**：`docs/api.md`、`docs/database.md`、`docs/deployment.md` 已移入 `docs/temp/`，标注了替代文档位置。建议确认无遗漏后删除。

3. **gRPC 契约文档缺失**：本服务依赖的 Identity、Student、Mistake 三个 gRPC 服务的 proto 文件不在本项目中，而是在独立的 Contract 包中。Integration/ 下已补充各系统的接口规格，但 proto 文件本身的位置仍需人工补充。

4. **前端文档缺失**：`frontend/` 目录下的 Vue 3 前端代码未包含在文档整理范围内。如需补充，建议单独整理。

5. **配置安全**：`appsettings.json` 中包含 AppId、AppSecret、ApiKey 等敏感信息，建议移至环境变量或 Secret Manager。
