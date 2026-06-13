# 图片代理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：从 OSS 读取图片
- [ ] FR-02：按尺寸生成缩略图
- [ ] FR-03：路径安全验证
- [ ] FR-04：缓存缩略图

## 详细的验收标准

### AC-FR-01：读取图片
- Given path 指向 OSS 中存在的图片
- When 调用 GET /api/image?path=xxx
- Then 返回图片二进制数据

### AC-FR-02：缩略图尺寸
- Given size=small (100px), thumbnail (200px), medium (800px), full (原图)
- When 调用 GET /api/image?path=xxx&size=small
- Then 返回对应尺寸的缩略图

### AC-FR-03：路径安全
- Given path 包含 ".." 或以 "/" 开头
- When 调用 GET /api/image
- Then 返回 400

## 非功能需求

- 缩略图 JPEG 质量：Small=70, Thumbnail=75, Medium=85
- 缩放算法：Lanczos3
- 原图缓存：Cache-Control: public, max-age=3600
- 缩略图缓存：Cache-Control: public, max-age=7200
- 内存缓存：2 小时滑动过期

## 测试策略

- [当前无测试覆盖]
