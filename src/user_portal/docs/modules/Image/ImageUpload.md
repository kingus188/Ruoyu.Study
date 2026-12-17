# Student image uploads

The capture panel uploads one JPEG/PNG per PUT to `/api/students/{student}/worksheet-pages` and saves ordered receipts at `/api/students/{student}/worksheets/{id}`. Saving a worksheet creates an archive without starting analysis. The shared picker offers to remove exact duplicate pages, open an existing upload or reuse an exam page with confirmation. A failed request retains the selection, page receipts and archive ID for manual retry across tab changes. Switching students or signing out clears the draft. See the [archive contract and rollout](../../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#exact-page-checks).

Homework and daily check-ins stage attachments through Student. The shared staging and fingerprint lookup endpoints have the following contracts.

## 当前契约

| 端点 | 当前行为 |
|---|---|
| `POST /api/image/upload-part` | multipart 表单取第一个文件；不绑定学生。请求体上限 20MB，单张上限 15MB。成功返回 `{ partId, ossPath, size }` |
| `POST /api/image/check-images` | 请求体 `studentId`、`imageHashes`；返回每张图片是否已存在及所属上传记录 |

学生归属：`check-images` 只接受当前账户可访问的学生，并只把服务端规范学生 ID 转发给 Student；缺少学生、学生不属于当前账户或查询与请求体学生不一致时返回 403 `STUDENT_FORBIDDEN`，不调用 Student。完整规则见 [学生归属校验](../../api.md#学生归属校验)。`upload-part` 不绑定学生，不做归属校验。

错误与失败：

| 场景 | 结果 |
|---|---|
| `upload-part` 表单读取失败 | 400 "图片数据读取失败" |
| `upload-part` 缺少文件或文件为空 | 400 "缺少图片文件" |
| `upload-part` 单张超过 15MB | 400 "单张图片不能超过15MB" |
| `upload-part` Student 暂存返回失败 | 400，消息为 Student 返回的错误信息 |
| `upload-part` 暂存过程抛出异常 | 400 "图片保存失败，请重试" |
| `check-images` 的 `imageHashes` 为空 | 400 "缺少图片哈希" |
| `check-images` 调用 Student 抛出异常 | 502，无响应体 |

## Verification

Student Portal HTTP regressions cover attachment staging, student ownership, retired routes, ordered multipart admission and rejection above the worksheet limit. Frontend tests exercise the capture flow and historical record actions.

```bash
dotnet test src/user_portal/backend/UserPortal.sln --configuration Release
node --test tests/frontend/emenda-workspace.test.cjs tests/frontend/pending-returned-records.test.cjs
```
