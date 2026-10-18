# 审核操作 — 设计说明 (DESIGN)

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

## 文件结构

```
backend/Controllers/MistakeController.cs   # ReviewItem
backend/Models/MistakeModels.cs            # ReviewMistakeItemRequest (API 模型)
frontend/src/components/ReviewDetail.vue   # 审核详情抽屉
```

## 关键接口签名

```csharp
[HttpPost("review-item")]
Task<IActionResult> ReviewItem([FromBody] Models.ReviewMistakeItemRequest request, CancellationToken cancellationToken)
```

```csharp
// API 请求模型（teacher_portal/backend/Models/MistakeModels.cs）
public class ReviewMistakeItemRequest
{
    public string Id { get; set; } = string.Empty;
    public int ReviewStatus { get; set; }      // 2=Confirmed, 3=Rejected
    public string? RootCause { get; set; }
    public int? Grade { get; set; }
    public int? Subject { get; set; }
    public string? ReturnReason { get; set; }  // 仅 Rejected 时使用，必填
}
```

## 科目权限校验

ReviewItem 在执行审核操作前，必须校验教师是否有权审核该错题的科目：

1. **获取教师科目**：通过 `TeacherDbService.GetSubjectsByUserId` 获取当前教师的科目列表
2. **无科目教师**：若教师未分配任何科目，直接返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用 Mistake
3. **请求中包含 Subject（改科目）**：请求的 Subject 必须在教师科目列表中，否则返回 403，不调用 Mistake
4. **错题当前科目**：无论请求是否包含 Subject，都通过 `GetMistakeItemAsync` 读取错题，错题当前科目必须在教师科目列表中；错题不存在返回 404
5. **权限不足**：返回 403 `{ success: false, errorCode: "MISTAKE_SUBJECT_FORBIDDEN", message: "您没有该科目的查看权限" }`，不调用审核写入

此校验确保教师只能审核自己负责科目的错题，防止跨科目越权审核：请求中的 Subject 不能代替错题本身的科目授权（IKMMZ1）。在教师自己的科目之间改科目（纠正 AI 分类）仍允许，改到授权范围外的科目被拒绝，与 `add-item` 的规则一致。

## 退回原因校验（FR-05）

当 `ReviewStatus == 3`（退回）时，后端在科目权限校验之前/之后会校验 `ReturnReason`：

- `ReturnReason` 为 null、空字符串或仅空白 → 返回 `400 BadRequest`，`{ success: false, message: "退回原因不能为空" }`，不调用 mistake gRPC
- `ReturnReason` 非空 → 透传给 mistake gRPC 的 `return_reason` 字段

> 注意：确认（ReviewStatus=2）时不校验 `ReturnReason`，该字段在确认场景下被忽略。

## 审核流程

教师在前端的操作流程：

1. 点击待审核条目 → 打开 ReviewDetail 抽屉
2. 查看完整图片、AI 生成的 root_cause（可编辑）、科目/年级（可编辑）
3. 点击"确认" → 调用 POST /api/mistake/review-item `{ id, reviewStatus: 2, rootCause, grade, subject }`
4. 点击"退回" → 弹出模态框要求填写退回原因 → 填写后调用 POST /api/mistake/review-item `{ id, reviewStatus: 3, rootCause, grade, subject, returnReason }`

> 编排（图片迁移、删除 MistakeItem、创建退回记录、标记上传记录 Returned）已下沉到 mistake 服务 gRPC 层（`MistakeServiceImpl.ReviewMistakeItem`），teacher_portal 仅负责科目权限校验、退回原因校验和 gRPC 透传。

## 数据流 — 单条确认

```
POST /api/mistake/review-item { id, reviewStatus: 2, rootCause, grade, subject }
  ├─ 校验教师科目权限
  ├─ MistakeGrpcService.ReviewMistakeItemAsync(reviewStatus=2)
  │     └─ [mistake gRPC 层内部] 确认 + 迁移图片 uploads/→mistakes/ + 移除上传记录图片引用
  └─ 返回 { success: true }
```

## 数据流 — 单条退回

```
POST /api/mistake/review-item { id, reviewStatus: 3, rootCause, grade, subject, returnReason }
  ├─ 校验教师科目权限
  ├─ 校验 returnReason 非空（否则 400 "退回原因不能为空"）
  ├─ MistakeGrpcService.ReviewMistakeItemAsync(reviewStatus=3, return_reason=returnReason)
  │     └─ [mistake gRPC 层内部]
  │          ├─ 迁移图片 mistakes/→uploads/
  │          ├─ 删除该 MistakeItem
  │          ├─ CreateReturnedRecordAsync(studentId, paths, comments, returnReason)
  │          │     └─ returnReason 写入 image_upload_record.return_reason
  │          └─ 若该 sourceUploadId 无剩余待审核条目 → MarkUploadRecordAsReturned
  └─ 返回 { success: true }
```

## 前端 UI 文案（FR-07）

`ReviewDetail.vue` 中所有与 Rejected 相关的文案统一使用"退回"，不再使用"退回"：

| 位置 | 文案 |
|------|------|
| 退回按钮 | "退回" |
| 提交中状态 | "处理中..." |
| 成功 Toast | "已退回" |
| 退回原因模态框标题 | "退回错题" |
| 退回原因输入框占位 | "请输入退回原因" |

## 依赖的外部服务

- Mistake Service: `ReviewMistakeItemAsync`（含确认/退回的完整后审核编排），`GetMistakeItemAsync`（科目权限校验时使用）
- Student Service (Learning): 不再由 teacher_portal 直接调用（编排已下沉到 mistake gRPC 层）
