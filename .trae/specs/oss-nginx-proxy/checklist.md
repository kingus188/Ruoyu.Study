# Checklist

## 阶段 1：S3OssService PublicEndpoint 支持

- [x] `OssOptions` 类包含 `PublicEndpoint` 属性
- [x] `S3OssService` 构造函数接受 `publicEndpoint` 参数
- [x] `GetPresignedUrlAsync` 在 `PublicEndpoint` 非空时替换 URL 主机
- [x] `GetPresignedUrlsAsync` 同样应用主机替换
- [x] `PublicEndpoint` 为空时行为与改动前完全一致
- [x] 各服务 `appsettings.json` 包含 `PublicEndpoint` 配置
- [x] 各服务 Program.cs 正确传递 `PublicEndpoint` 到 S3OssService
- [x] Testing 配置中 `PublicEndpoint` 为空或不影响本地开发

## 阶段 2：Nginx 配置

- [x] User Portal Nginx 包含 `/oss/` location，代理到 `ruoyu-seaweedfs:8333`
- [x] User Portal `/oss/` location 设置 `Host: ruoyu-seaweedfs:8333`
- [x] User Portal `/oss/` location 添加缓存头
- [x] Teacher Portal Nginx 包含 `/oss/` location，配置同上
- [x] Admin Portal 新增 Nginx 容器和配置
- [x] Admin Portal Nginx 包含 `/oss/` 代理和 `/api/` 代理
- [x] Admin Portal 前后端分离部署（Nginx + Kestrel）

## 阶段 3：验证

- [ ] User Portal 上传图片后，`/api/image` 返回 302 到 `https://ry.zhoufan.asia/oss/...`
- [ ] 302 目标 URL 可正常访问图片
- [ ] Teacher Portal 审核错题时图片正常显示
- [ ] Admin Portal 审计时图片正常显示
- [ ] SeaweedFS 签名验证通过（Nginx Host 头正确）
- [ ] 过期 presigned URL 返回 403
