# Tasks

## 阶段 1：S3OssService PublicEndpoint 支持

- [x] Task 1.1: OssOptions 新增 PublicEndpoint 属性
  - [x] 在 `OssOptions` 类中新增 `public string? PublicEndpoint { get; set; }`

- [x] Task 1.2: S3OssService 构造函数接受 publicEndpoint 参数
  - [x] 修改 `S3OssService` 构造函数，新增 `string? publicEndpoint = null` 参数
  - [x] 存储 `_publicEndpoint` 字段

- [x] Task 1.3: GetPresignedUrlAsync 主机替换
  - [x] 在 `GetPresignedUrlAsync` 方法末尾，若 `_publicEndpoint` 非空，将内部 URL 的 scheme+host 替换为 `_publicEndpoint` + `/oss`
  - [x] 保留原始 path 和 query string（签名参数）
  - [x] 在 `GetPresignedUrlsAsync` 中同样处理每个 URL（通过调用 GetPresignedUrlAsync 自动继承）

- [x] Task 1.4: 各服务 appsettings.json 新增 PublicEndpoint 配置
  - [x] `ruoyu.student/src/Host/appsettings.json` 新增 `"PublicEndpoint": "https://ry.zhoufan.asia"`
  - [x] `ruoyu.mistake/src/Host/appsettings.json` 同上
  - [x] `admin_portal/backend/appsettings.json` 同上
  - [x] `ruoyu.questionBank/src/Host/appsettings.json` 同上
  - [x] `ruoyu.docretrieval/src/Host/appsettings.json` 同上
  - [x] Testing 配置文件中 PublicEndpoint 为空（不影响本地开发）

- [x] Task 1.5: 各服务 DI 注册传递 PublicEndpoint
  - [x] Student Program.cs 传入 `ossOptions.PublicEndpoint`
  - [x] Mistake Program.cs 传入 `ossConfig.PublicEndpoint`
  - [x] Admin Portal Program.cs 传入 `ossConfig.PublicEndpoint`
  - [x] QuestionBank Program.cs 传入 `options.PublicEndpoint`
  - [x] DocRetrieval Program.cs 传入 `options.PublicEndpoint`

## 阶段 2：Nginx 配置

- [x] Task 2.1: User Portal Nginx 新增 `/oss/` location
  - [x] 在 `.31-user-portal-web.nginx.conf` 的 server 块中，在 `/api/image` 之前新增 `/oss/` location
  - [x] 配置：`proxy_pass http://ruoyu-seaweedfs:8333/;`（strip `/oss/` 前缀）
  - [x] 设置 `proxy_set_header Host ruoyu-seaweedfs:8333;`（签名验证需要）
  - [x] 添加缓存头 `add_header Cache-Control "public, max-age=3600" always;`
  - [x] 隐藏 S3 内部头 `proxy_hide_header x-amz-request-id;` 和 `proxy_hide_header x-amz-id-2;`

- [x] Task 2.2: Teacher Portal Nginx 新增 `/oss/` location
  - [x] 在 `.21-teacher-portal-web.nginx.conf` 的 server 块中新增 `/oss/` location
  - [x] 配置同 Task 2.1

- [x] Task 2.3: Admin Portal 新增 Nginx 容器和配置
  - [x] 创建 `.10-admin-portal-web.nginx.conf`（含 /oss/ 代理 + /api/ 代理 + SPA 入口）
  - [x] 创建 `.10-admin-portal-web.Dockerfile`（多阶段构建：node:20-alpine → nginx:1.30.0-alpine）
  - [x] 修改 `10-admin-portal.build.sh` → 新增 web 容器构建和启动

## 阶段 3：验证

- [ ] Task 3.1: 端到端验证 presigned URL 流程
  - [ ] 启动完整环境
  - [ ] 通过 User Portal 上传图片，验证 `/api/image?path=...&size=small` 返回 302 到 `https://ry.zhoufan.asia/oss/ruoyu-study/...`
  - [ ] 验证 302 目标 URL 可正常访问图片
  - [ ] 通过 Teacher Portal 审核错题，验证图片可正常显示
  - [ ] 通过 Admin Portal 审计查看图片，验证图片可正常显示

- [ ] Task 3.2: 验证签名正确性
  - [ ] 确认 Nginx 代理后 SeaweedFS 签名验证通过
  - [ ] 确认过期 presigned URL 返回 403

# Task Dependencies

- Task 1.1 → Task 1.2 → Task 1.3（顺序依赖）
- Task 1.3 → Task 1.4 → Task 1.5（代码改完才能改配置）
- Task 2.1 和 Task 2.2 可并行
- Task 2.3 独立于 Task 2.1/2.2
- 阶段 1 + 阶段 2 → Task 3.1/3.2（验证依赖全部实现完成）
