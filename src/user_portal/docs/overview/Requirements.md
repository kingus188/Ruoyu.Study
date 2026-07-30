# 服务级需求 (Requirements)

## 服务概述

User Portal 是面向学生用户的 BFF 服务，为 Vue 3 前端提供统一的 REST API。

## 核心需求摘要

| 编号 | 需求 | 所属模块 |
|------|------|----------|
| REQ-01 | 学生用户通过短信验证码登录系统 | [Auth/SmsLogin](../modules/Auth/SmsLogin/01-FEATURE.md) |
| REQ-02 | 已登录用户检查是否为教师身份 | [Auth/TeacherCheck](../modules/Auth/TeacherCheck/01-FEATURE.md) |
| REQ-03 | 学生用户上传错题图片（两阶段：暂存 + 提交） | [Image/ImageUpload](../modules/Image/ImageUpload/01-FEATURE.md) |
| REQ-04 | 前端按不同尺寸获取图片（含缩略图） | [MistakeUploadBff.Shared](../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md) |
| REQ-05 | 学生用户查看和删除错题 | [Mistake/MistakeManagement](../modules/Mistake/MistakeManagement/01-FEATURE.md) |
| REQ-06 | 学生用户设置默认学生身份 | [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md) |
| REQ-07 | 学生用户管理上传记录（查看、删除、追加图片） | [UploadRecord/UploadRecordManagement](../modules/UploadRecord/UploadRecordManagement/01-FEATURE.md) |
| REQ-08 | 前端获取枚举选项（年级、学科、状态等） | [PortalAuthBff.Shared](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md) |

## 非功能需求

| 类别 | 需求 |
|------|------|
| 认证 | 所有业务 API（除显式标注 AllowAnonymous 的接口外）需要 JWT Bearer Token |
| CORS | 允许配置的源（默认 localhost:5173/5174）跨域访问 |
| 请求限制 | 请求体最大 20MB，单张图片最大 15MB |
| 缓存 | 缩略图内存缓存 2 小时滑动过期；原图响应 Cache-Control: max-age=3600 |
| 降级 | 下游 gRPC 服务不可用时返回 502；Student Service 登录查询失败时降级为 hasStudent=false |
| 可观测性 | 健康检查端点 GET /health（AllowAnonymous） |
| API 文档 | 开发环境提供 Swagger UI |
