# 每日打卡提交

`POST /api/student/homework/{id}/daily-submit` 提交周期性打卡任务当天的图片。`id` 是该学生自己的打卡作业 ID（PeriodicCheckIn 每个学生一行）。图片转正规则遵循 [ADR-0005](../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)。

## Student panel

“今日签到”, or a click on today in the calendar, expands a check-in panel inside the
homework detail drawer. The student can take a photo or choose up to 9 from the
album. Each photo is staged through `/api/image/upload-part` as soon as it is
chosen. Photos can be enlarged, replaced and reordered as in
[normal homework](./NormalHomeworkSubmission.md); a replacement is staged at once.
A failed photo can be retried in place or removed. “签到” stays disabled
until every photo is staged. If the sign-in fails, the photos are staged again
before the next attempt. Verification:
`node --test tests/frontend/student-homework-submit.test.cjs`.

## 请求体

```json
{
  "studentId": "uuid",
  "subDate": "2026-07-15",
  "partIds": ["0123456789abcdef0123456789abcdef"],
  "timezoneOffsetMinutes": 480
}
```

- 浏览器逐张调用 `/api/image/upload-part`，全部成功后只提交返回的 `partIds`，不得声明图片路径。
- `partIds` 去重（忽略大小写）后必须为 1–9 个，每个恰好 32 位十六进制字符。
- `subDate` 必须是严格的 `yyyy-MM-dd`；`timezoneOffsetMinutes` 为 UTC 偏移分钟数（东正西负），由 Homework 判断“今天”。
- 兼容旧页面：缺少 `partIds` 时接受旧字段 `imagePaths`，但每一项都必须精确为 `uploads/staging/{32 位十六进制}/upload.jpg`，BFF 将其转换为 `partIds` 后按同一流程处理。同时提供两个字段属于无效请求。

## 处理流程

1. 解析并规范化请求体，校验日期和图片引用；失败时不访问任何下游服务。
2. 校验当前账号可访问该 `studentId`。
3. 预检：以已验证的学生调用 Homework `GET api/student/homework/{id}/calendar`，确认作业存在、是打卡任务且属于该学生；失败时原样返回 Homework 响应。
4. 调用 Student `POST /api/oss/homework-images/promote`，把暂存图片转正为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`。
5. 只把 Student 返回的正式路径、已验证的 `studentId`、`subDate` 和 `timezoneOffsetMinutes` 转发给 Homework。
6. Homework 明确返回失败响应（4xx/5xx）时，BFF 调用 Student `POST /api/oss/homework-images/delete` 删除本次转正的路径，再返回 Homework 响应。调用 Homework 抛出异常（网络错误、超时、取消）时结果未知，不删除图片，异常照常向上传播。

## 错误

| errorCode | HTTP | 场景 |
|-----------|------|------|
| `HOMEWORK_INVALID_REQUEST` | 400 | JSON 无效、字段类型错误、大小写重复字段冲突、同时提供 `partIds` 和 `imagePaths` |
| `HOMEWORK_INVALID_DATE` | 400 | `subDate` 不是严格 `yyyy-MM-dd` 或日期不存在 |
| `HOMEWORK_INVALID_IMAGE_PATH` | 400 | `partId` 格式错误，或旧字段 `imagePaths` 中存在非暂存路径；Homework 也用此码拒绝不在本作业本学生前缀内的路径 |
| `HOMEWORK_INVALID_IMAGE_COUNT` | 400 | 去重后没有图片或超过 9 张 |
| `HOMEWORK_FORBIDDEN` | 403 | 当前账号不能访问该学生，或学生信息获取失败 |
| `HOMEWORK_IMAGE_PROMOTION_FAILED` | 400 | 暂存图片已过期或 Student 转正失败；不会调用 Homework 提交 |
| Homework 返回的错误码 | 原状态码 | 预检失败（如 `HOMEWORK_NOT_FOUND`、`HOMEWORK_NOT_PERIODIC`、`HOMEWORK_NOT_OWNER`）或提交失败（如 `HOMEWORK_NOT_TODAY`、`HOMEWORK_OUT_OF_RANGE`） |

## 同日重复提交与历史数据

- 同一天再次提交会覆盖当天的图片列表；被替换的旧图片不删除，成为未被引用的对象（存储审计已随 ADR-0030 退役，目前没有机制识别它们）。
- 已存储暂存路径的历史打卡行不迁移，学生端和教师端日历照常显示。
- 若客户端重新提交已成功使用过的 `partIds` 且 Homework 随后失败，补偿删除可能影响仍被上一次提交引用的图片；一次性作业存在同样窗口。

## 发布与回滚顺序

发布顺序：User Portal API → Homework → User Portal Web。新 API 只转发转正后的路径，新旧 Homework 都能接受。Web 和 Homework 可以随时回滚；User Portal API 只能在 Homework 回滚之后回滚，因为旧 API 会转发新 Homework 拒绝的暂存路径。

Homework 侧的路径规则见 [周期性打卡提交](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/PeriodicCheckInSubmission.md)，Student 转正接口见 [Homework 图片转正](https://github.com/philfanzhou/Studia/blob/main/docs/Integration/Oss/HomeworkImagePromotion.md)。
