# 图片查看与缩略图 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为前端应用，我希望按不同尺寸获取图片，以便优化加载体验和带宽使用。

补充约束：缩略图使用内存缓存，避免重复生成。

## 功能要求清单

- [ ] FR-01：从 OSS 下载图片并返回给客户端
- [ ] FR-02：按指定尺寸生成缩略图
- [ ] FR-03：路径安全校验
- [ ] FR-04：设置 HTTP 缓存头

## 详细的验收标准

### AC-FR-01：下载图片

- **Given** OSS 对象存在且数据有效（≥16 字节）
- **When** 调用 GET /api/image?path={path}&size=full
- **Then** 返回 200，Content-Type 根据扩展名确定，Cache-Control: public, max-age=3600

- **Given** OSS 对象不存在
- **When** 调用 GET /api/image?path={path}
- **Then** 返回 404

- **Given** OSS 返回空流
- **When** 调用 GET /api/image?path={path}
- **Then** 返回 404

- **Given** OSS 返回数据过小（<16 字节）
- **When** 调用 GET /api/image?path={path}
- **Then** 返回 404

### AC-FR-02：生成缩略图

- **Given** 图片宽度 > 目标尺寸
- **When** 调用 GET /api/image?path={path}&size=small
- **Then** 返回缩放后的 JPEG 图片，宽度=100px

- **Given** 图片宽度 ≤ 目标尺寸
- **When** 调用 GET /api/image?path={path}&size=small
- **Then** 返回原图（不放大）

- **Given** 缩略图已缓存
- **When** 再次请求相同路径和尺寸
- **Then** 直接返回缓存数据

### AC-FR-03：路径安全校验

- **Given** path 包含 ".."
- **When** 调用 GET /api/image?path=../secret
- **Then** 返回 400，"非法路径"

- **Given** path 以 "/" 或 "\\" 开头
- **When** 调用 GET /api/image?path=/etc/passwd
- **Then** 返回 400，"非法路径"

### AC-FR-04：HTTP 缓存头

- **Given** size=full
- **When** 返回图片
- **Then** Cache-Control: public, max-age=3600, X-Content-Type-Options: nosniff

- **Given** size≠full
- **When** 返回缩略图
- **Then** Cache-Control: public, max-age=7200, X-Content-Type-Options: nosniff

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 路径遍历防护；X-Content-Type-Options: nosniff |
| 性能 | 缩略图内存缓存 2 小时滑动过期 |
| 可靠性 | OSS 异常时返回 404，不暴露内部错误 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：路径遍历、对象不存在、空流、数据过小
