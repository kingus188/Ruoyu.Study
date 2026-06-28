# 审核操作 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：单条审核（确认/退回）通过 POST /api/mistake/review-item
- [ ] FR-02：确认后清理上传记录（RemoveImagesFromRecord + DeleteUploadRecordAfterReview）
- [ ] FR-03：退回后迁移回原位置并创建退回记录
- [ ] FR-04：退回后如果上传记录无剩余条目，标记为已退回
- [ ] FR-05：退回时必须填写退回原因（returnReason），后端校验非空；前端在点击"退回"按钮时弹出模态框输入退回原因，未填写不允许提交
- [ ] FR-06：退回原因通过 gRPC `return_reason` 字段透传到 mistake 服务，再由 mistake 服务透传到 student 服务 `CreateReturnedRecordAsync` 写入 `image_upload_record.return_reason` 字段
- [ ] FR-07：UI 显示文案统一使用"退回"（不再使用"退回"）：按钮文字、提交中状态、Toast 提示均使用"退回"

## 详细的验收标准

### AC-FR-01：单条确认
- Given 错题 ID 存在，reviewStatus=2
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 确认成功，Student Service 清理上传记录

### AC-FR-02：单条退回
- Given 错题 ID 存在，reviewStatus=3，returnReason 非空
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 退回成功，迁移回原位置，检查剩余条目，创建退回记录携带 return_reason

### AC-FR-03：退回原因必填
- Given 错题 ID 存在，reviewStatus=3，returnReason 为空或仅空白
- When 调用 POST /api/mistake/review-item
- Then 返回 400 / `{ success: false, message: "退回原因不能为空" }`，不调用 mistake gRPC

### AC-FR-04：前端 UI 文案
- Given 教师打开审核详情抽屉
- When 查看操作按钮
- Then 退回按钮显示"退回"（不再显示"退回"）；提交中显示"处理中..."；Toast 成功提示"已退回"

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 ReviewItem 相关测试
- 新增测试：退回原因为空时返回 400；退回原因非空时正常透传
