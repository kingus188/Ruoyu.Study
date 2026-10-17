# 图片上传 — 详细需求规格 (SPEC)

> **共享库文档引用**：本模块的端点清单（upload-part / upload / check-images / GET /api/image 图片代理）、DTO、三段上传协议、SHA-256 去重等设计由共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 提供，单一事实源位于 [common BFF 共享库文档 — MistakeUploadBff](../../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)。本文档仅保留 user_portal 视角的验收标准与设计取舍（client_hashes 透传机制），端点实现位于共享库，不在 user_portal 本地 backend 中。

## 功能概述和用户故事

作为学生用户，我希望上传错题图片，以便系统帮我分析和归类错题。

补充约束：两阶段上传设计，阶段 1 通过 gRPC StageImage 暂存图片，阶段 2 提交到 Student Service 完成入库。

## 功能要求清单

- [ ] FR-01：通过 gRPC StageImage 上传图片片段到 staging 区域
- [ ] FR-02：提交图片上传（将 staging 路径提交给 Student Service）
- [ ] FR-03：检查图片是否已存在（按哈希查重）
- [ ] FR-04：gRPC 调用失败时清理已暂存的 staging 文件
- [ ] FR-05：在 upload-part 阶段流式计算 SHA-256，缓存到进程内 `IMemoryCache`（key=stagingPath，TTL=1h），在 upload 阶段透传 `client_hashes` 给后端，使后端免去回下载 staging 算哈希

## 详细的验收标准

### AC-FR-01：上传图片片段

- **Given** 请求包含有效图片文件（≤15MB）
- **When** 调用 POST /api/image/upload-part
- **Then** 调用 Student gRPC StageImage，返回 200，包含 partId、ossPath、size；同时计算图片字节 SHA-256（64 位小写 hex），以 `stagingPath` 为 key 写入 `IMemoryCache`，TTL=1 小时；返回体不暴露哈希

- **Given** 请求未包含文件或文件为空
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"缺少图片文件"

- **Given** 图片文件超过 15MB
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"单张图片不能超过15MB"

- **Given** 请求体读取失败（InvalidDataException/IOException）
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"图片数据读取失败"

- **Given** StageImage gRPC 调用失败
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"图片保存失败，请重试"；不写缓存

### AC-FR-02：提交图片上传

- **Given** studentId 非空，partIds 非空且格式合法，Student Service 返回成功
- **When** 调用 POST /api/image/upload
- **Then** 返回 200，包含 success=true、uploadRecordId、imageCount

- **Given** studentId 为空或学生不属于当前账户
- **When** 调用 POST /api/image/upload
- **Then** 返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)），不调用 Student

- **Given** partIds 为空
- **When** 调用 POST /api/image/upload
- **Then** 返回 400，"请至少上传一张图片"

- **Given** partId 包含非字母数字字符
- **When** 调用 POST /api/image/upload
- **Then** 返回 400，"无效的上传片段标识"

- **Given** Student Service gRPC 调用失败
- **When** 调用 POST /api/image/upload
- **Then** 返回 502，并尝试清理 staging 文件

### AC-FR-03：图片查重

- **Given** studentId 非空，imageHashes 非空
- **When** 调用 POST /api/image/check-images
- **Then** 返回 200，包含每张图片的存在状态和关联记录

- **Given** studentId 为空或学生不属于当前账户
- **When** 调用 POST /api/image/check-images
- **Then** 返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)），不调用 Student

- **Given** imageHashes 为空
- **When** 调用 POST /api/image/check-images
- **Then** 返回 400，"缺少图片哈希"

### AC-FR-04：失败清理

- **Given** 图片上传 gRPC 调用失败
- **When** 返回 502 之前
- **Then** 尝试删除已暂存的 staging 文件（忽略清理失败）

### AC-FR-05：哈希缓存与 client_hashes 透传

- **Given** upload-part 成功返回 stagingPath
- **When** 同一 BFF 进程内调用 upload/append-images 提交该 stagingPath
- **Then** 从 `IMemoryCache` 读取到对应哈希；若全部 stagingPath 都命中，则将 `client_hashes` 填入 gRPC 请求一并下发；后端据此跳过 OSS 下载

- **Given** 某个 stagingPath 在缓存中缺失（BFF 重启、TTL 过期、跨进程）
- **When** 调用 upload/append-images
- **Then** 不发送 `client_hashes`（发送空列表），由后端兜底下载 staging 自行计算哈希；上传流程不中断

- **Given** upload-part gRPC 失败
- **When** 后续 upload 提交该 stagingPath
- **Then** 缓存无该 key（未写入），upload 走兜底路径

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | upload-part 和 upload 需要认证；partId 校验防止路径注入；SHA-256 哈希仅在 BFF 进程内存中临时缓存（TTL=1h），不落盘、不写日志、不暴露给前端 |
| 可靠性 | gRPC 失败时清理 staging 文件，避免孤立文件；`client_hashes` 缓存缺失时后端兜底，去重语义不受影响 |
| 性能 | staging 路径使用 Student gRPC StageImage，支持后续批量移动；BFF 透传 `client_hashes` 后后端免去 staging 回下载，节省 OSS 流量与内存 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：文件为空、文件过大、StageImage gRPC 调用失败、Upload gRPC 调用失败、无效 partId
