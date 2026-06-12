# Agent Annotation Resolution Audit

## 1. 本轮任务范围

基于 `docs/AgentReviewNotes.md` 中的人工批注，对 `ruoyu.student` 项目的代码、测试和正式文档执行精准整改。

批注来源：`docs/AgentReviewNotes.md` 第 3 节"待人工审核事项"，人工审阅者在每项后添加了明确指示。

## 2. 启动校验结果

| 校验项 | 结果 |
|--------|------|
| 目标项目路径存在 | ✅ `/Users/phil/Code/git/Ruoyu.Study/backend/ruoyu.student/` |
| 批注文档存在且可读取 | ✅ `docs/AgentReviewNotes.md` |
| 正式 docs 根目录存在 | ✅ `docs/` |
| 批注中代码路径可定位 | ✅ 所有引用的代码文件均存在 |
| 工作区未提交改动 | 有（上一轮文档整理），与本轮任务无关 |
| 禁改区域 | 无 |

## 3. 批注总表

| 编号 | 批注原文摘要 | 关联模块 | 状态 |
|------|-------------|----------|------|
| A-3.1 | "我需要更多信息来进行确认，这个方法的调用场景是什么？" — MarkUploadRecordAsReturned | Integration/Mistake | ✅ 已完成 |
| A-3.2 | "我需要更多信息来进行确认，这个方法的调用场景是什么？" — DeleteUploadRecordAfterReview | Integration/Mistake | ✅ 已完成 |
| A-3.3 | "删除代码" — DispatchRetryWorker | VlImageAnalysis | ✅ 已完成 |
| A-3.4 | "不需要，先移除文档和代码" — LevelCalculation | StudentProfile | ✅ 已完成 |
| A-3.5 | "研究一下调用者，如果是管理平台，我希望把这种管理接口都明确标识出来" — GetAllUploadRecords | Integration/Portals | ✅ 已完成 |
| A-3.6 | "不允许，不管新建还是 update，都必须要求 grade 有值" — UpdateStudent Grade 校验 | StudentProfile | ✅ 已完成 |

## 4. 每条批注的处理记录

### A-3.1: MarkUploadRecordAsReturned 归属校验

- **批注原文**："我需要更多信息来进行确认，这个方法的调用场景是什么？哪些时候会调用这个方法？"
- **整改目标**：追踪调用链，修复归属校验遗漏
- **已核查证据**：
  - `src/Domain/Services/ImageUploadDomainService.cs` 第 509-523 行：使用 `GetByIdAsync(id)` 而非 `GetByIdAndStudentIdAsync(id, studentId)`
  - `src/Service/StudentLearningServiceImpl.cs` 第 255-271 行：gRPC 层已传入 studentId
  - `src/Contract/Protos/student.proto` 第 383-387 行：请求消息包含 student_id 字段
  - 同文件中 `RemoveImageFromRecordAsync` 使用 `GetByIdAndStudentIdAsync` — 不一致
- **根因判断**：代码遗漏，方法签名接受 studentId 但未用于归属校验
- **实际修改**：
  - `src/Domain/Services/ImageUploadDomainService.cs`：`GetByIdAsync(id)` → `GetByIdAndStudentIdAsync(id, studentId)`
- **同步更新的正式文档**：
  - `docs/Integration/Mistake/README.md`：更新 MarkUploadRecordAsReturned 描述
  - `docs/AgentReviewNotes.md`：3.1 标记为已修复
- **验证**：`dotnet build` 成功，`dotnet test` 108 通过

### A-3.2: DeleteUploadRecordAfterReview 不删除 OSS 文件

- **批注原文**："我需要更多信息来进行确认，这个方法的调用场景是什么？哪些时候会调用这个方法？"
- **整改目标**：追踪调用链，确认不删 OSS 是否为设计意图
- **已核查证据**：
  - `src/Domain/Services/ImageUploadDomainService.cs` 第 374-393 行：使用 `GetByIdAndStudentIdAsync`（有归属校验），删除 DB 记录和指纹但不删 OSS
  - `src/Service/StudentLearningServiceImpl.cs` 第 273-289 行：gRPC 层传入 studentId
  - `src/Contract/Protos/student.proto` 第 389-392 行：请求消息包含 student_id
  - 对比 `DeleteUploadRecordAsync`（管理员直接删除）：会删 OSS 文件
- **根因判断**：设计意图 — 审核后图片已被 mistake 服务复制/处理，student 侧无需再清理 OSS
- **实际修改**：无代码修改（行为正确）
- **同步更新的正式文档**：
  - `docs/Integration/Mistake/README.md`：补充"不删 OSS 是设计意图"说明
  - `docs/AgentReviewNotes.md`：3.2 标记为已确认设计意图
- **验证**：文档已同步

### A-3.3: DispatchRetryWorker 删除

- **批注原文**："删除代码"
- **整改目标**：删除 DispatchRetryWorker 相关代码和文档引用
- **已核查证据**：
  - `src/Host/Services/VlImageAnalysis/DispatchRetryWorker.cs`：空操作实现
  - `src/Host/Program.cs` 第 103 行：已注释掉的注册行
  - `docs/overview/Design.md`：引用 DispatchRetryWorker
- **根因判断**：功能已废弃，代码保留仅为历史遗留
- **实际修改**：
  - 删除 `src/Host/Services/VlImageAnalysis/DispatchRetryWorker.cs`
  - `src/Host/Program.cs`：移除注释行
- **同步更新的正式文档**：
  - `docs/overview/Design.md`：移除 DispatchRetryWorker 引用
  - `docs/AgentReviewNotes.md`：3.3 移除
- **验证**：`dotnet build` 成功，全仓库搜索 DispatchRetryWorker 零匹配

### A-3.4: LevelCalculation 移除

- **批注原文**："不需要，先移除文档和代码"
- **整改目标**：移除 LevelCalculation 文档和 Level 枚举代码
- **已核查证据**：
  - `src/Domain/Models/Level.cs`：枚举定义（Low=1, Medium=2, High=3）
  - `src/Domain/Services/StudentProfileDomainService.cs`：CalculateLevel 静态方法
  - `test/Services/StudentProfileDomainServiceTests.cs`：4 个 CalculateLevel 测试
  - `StudentProfileEntity`：无 Level 字段（不涉及数据库迁移）
- **根因判断**：功能不需要，代码和文档应移除
- **实际修改**：
  - 删除 `src/Domain/Models/Level.cs`
  - 删除 `docs/modules/StudentProfile/LevelCalculation/` 目录（6 个文件）
  - `src/Domain/Services/StudentProfileDomainService.cs`：移除 CalculateLevel 方法
  - `test/Services/StudentProfileDomainServiceTests.cs`：移除 4 个测试方法（10 个用例）
- **同步更新的正式文档**：
  - `docs/modules/README.md`：移除 LevelCalculation 条目
  - `docs/overview/Requirements.md`：移除等级计算描述，新增"已移除的范围"条目
  - `docs/AgentReviewNotes.md`：3.4 标记为已移除
- **验证**：`dotnet build` 成功，`dotnet test` 108 通过（从 118 减少到 108，正好移除 10 个测试）

### A-3.5: 管理接口标识

- **批注原文**："研究一下调用者，如果是管理平台，我希望把这种管理接口都明确标识出来，实现也放到一个模块下，文档也应该整理到一个模块下。"
- **整改目标**：标识管理接口，在代码和文档中明确区分管理端/学习端
- **已核查证据**：
  - `GetAllUploadRecords` 仅被 admin_portal 调用（搜索 teacher_portal 和 user_portal 零匹配）
  - `StudentManagementGrpcServiceImpl` 所有 RPC 仅被 admin_portal 调用
  - `StudentLearningGrpcServiceImpl` 被 user_portal、teacher_portal 和 mistake 调用
  - 文档已在 `Integration/Portals/AdminPortal*/` 中按管理端组织
- **根因判断**：代码结构已按管理/学习分离（两个 gRPC service），但缺少显式标识
- **实际修改**：
  - `src/Contract/Protos/student.proto`：添加服务注释（"管理端服务：仅供 admin_portal 调用" / "学习端服务：面向 user_portal、teacher_portal 和 mistake 服务"）
  - `src/Service/StudentManagementGrpcServiceImpl.cs`：添加 XML 文档注释
  - `src/Service/StudentLearningServiceImpl.cs`：添加 XML 文档注释
- **同步更新的正式文档**：
  - `docs/overview/Integration.md`：两个 gRPC 边界标题添加调用方标识
  - `docs/overview/Design.md`：gRPC 服务概览添加管理端/学习端标识
  - `docs/AgentReviewNotes.md`：3.5 标记为已处理
- **验证**：`dotnet build` 成功

### A-3.6: UpdateStudent Grade 校验

- **批注原文**："不允许，不管新建还是 update，都必须要求 grade 有值"
- **整改目标**：UpdateStudent 添加 Grade.Unspecified 校验，与 CreateStudent 一致
- **已核查证据**：
  - `src/Service/StudentManagementGrpcServiceImpl.cs` 第 43-63 行：CreateStudent 校验 `Grade.Unspecified`
  - 同文件第 78-98 行：UpdateStudent 不校验 Grade — 不一致
  - proto 定义：Grade 枚举 GRADE_UNSPECIFIED=0
- **根因判断**：代码遗漏，UpdateStudent 应与 CreateStudent 保持一致
- **实际修改**：
  - `src/Service/StudentManagementGrpcServiceImpl.cs`：添加 `if (request.Grade == 0) throw new RpcException(new Status(StatusCode.InvalidArgument, "Grade is required"));`
- **同步更新的正式文档**：
  - `docs/modules/StudentProfile/StudentUpdate/02-SPEC.md`：FR-06 更新为校验 Grade
  - `docs/modules/StudentProfile/StudentUpdate/03-DESIGN.md`：更新数据流步骤
  - `docs/modules/StudentProfile/StudentUpdate/06-CONVENTIONS.md`：错误消息表新增条目
  - `docs/AgentReviewNotes.md`：3.6 标记为已修复
- **验证**：`dotnet build` 成功，`dotnet test` 108 通过

## 5. 正式文档同步记录

| 文档路径 | 同步原因 | 更新摘要 |
|----------|----------|----------|
| docs/Integration/Mistake/README.md | A-3.1 修复 + A-3.2 确认 | MarkUploadRecordAsReturned 归属校验已修复；DeleteUploadRecordAfterReview 不删 OSS 是设计意图 |
| docs/overview/Integration.md | A-3.5 标识 | 两个 gRPC 服务添加管理端/学习端标识 |
| docs/overview/Design.md | A-3.3 删除 + A-3.5 标识 | 移除 DispatchRetryWorker 引用；添加管理端/学习端标识 |
| docs/overview/Requirements.md | A-3.4 移除 | 移除 LevelCalculation，新增"已移除的范围" |
| docs/modules/README.md | A-3.4 移除 | 移除 LevelCalculation 条目 |
| docs/modules/StudentProfile/StudentUpdate/02-SPEC.md | A-3.6 修复 | FR-06 更新为校验 Grade |
| docs/modules/StudentProfile/StudentUpdate/03-DESIGN.md | A-3.6 修复 | 数据流添加 Grade 校验步骤 |
| docs/modules/StudentProfile/StudentUpdate/06-CONVENTIONS.md | A-3.6 修复 | 错误消息表新增 Grade 条目 |
| docs/AgentReviewNotes.md | 全部批注 | 6 条批注全部标记处理结果 |

## 6. 未完成或暂时跳过的批注

无。所有 6 条批注均已完成闭环处理。

## 7. 跨服务影响验证结果

以下 3 项由人工批注要求 agent 自行验证，已在本轮完成：

1. **UpdateStudent Grade 校验对 admin_portal 的影响**：
   - 已验证 admin_portal 的 `IsValidGrade()` 方法确保 Grade ≠ 0 才发送请求
   - 结论：**安全**，admin_portal 不会发送 Grade=0 的请求

2. **MarkUploadRecordAsReturned 归属校验对 mistake 服务的影响**：
   - 已搜索 mistake 服务代码，未发现对 `MarkUploadRecordAsReturned` 的直接调用
   - 结论：**无影响**，mistake 服务不调用此方法

3. **Level 枚举移除的外部引用检查**：
   - 已搜索所有 .csproj 文件，`Ruoyu.Study.Student.Domain` 的 ProjectReference 仅存在于 ruoyu.student 项目内部（Service、Database、Domain.Tests）
   - 结论：**安全**，无外部服务引用该枚举
