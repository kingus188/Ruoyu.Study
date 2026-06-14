# 图片上传 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为学生用户，我希望上传错题图片，以便系统帮我分析和归类错题。

补充约束：两阶段上传设计，阶段 1 通过 gRPC StageImage 暂存图片，阶段 2 提交到 Student Service 完成入库。

## 功能要求清单

- [ ] FR-01：通过 gRPC StageImage 上传图片片段到 staging 区域
- [ ] FR-02：提交图片上传（将 staging 路径提交给 Student Service）
- [ ] FR-03：检查图片是否已存在（按哈希查重）
- [ ] FR-04：gRPC 调用失败时清理已暂存的 staging 文件

## 详细的验收标准

### AC-FR-01：上传图片片段

- **Given** 请求包含有效图片文件（≤15MB）
- **When** 调用 POST /api/image/upload-part
- **Then** 调用 Student gRPC StageImage，返回 200，包含 partId、ossPath、size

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
- **Then** 返回 400，"图片保存失败，请重试"

### AC-FR-02：提交图片上传

- **Given** studentId 非空，partIds 非空且格式合法，Student Service 返回成功
- **When** 调用 POST /api/image/upload
- **Then** 返回 200，包含 success=true、uploadRecordId、imageCount

- **Given** studentId 为空
- **When** 调用 POST /api/image/upload
- **Then** 返回 400，"缺少学生ID"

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

- **Given** studentId 为空
- **When** 调用 POST /api/image/check-images
- **Then** 返回 400，"缺少学生ID"

- **Given** imageHashes 为空
- **When** 调用 POST /api/image/check-images
- **Then** 返回 400，"缺少图片哈希"

### AC-FR-04：失败清理

- **Given** 图片上传 gRPC 调用失败
- **When** 返回 502 之前
- **Then** 尝试删除已暂存的 staging 文件（忽略清理失败）

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | upload-part 和 upload 需要认证；partId 校验防止路径注入 |
| 可靠性 | gRPC 失败时清理 staging 文件，避免孤立文件 |
| 性能 | staging 路径使用 Student gRPC StageImage，支持后续批量移动 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：文件为空、文件过大、StageImage gRPC 调用失败、Upload gRPC 调用失败、无效 partId
