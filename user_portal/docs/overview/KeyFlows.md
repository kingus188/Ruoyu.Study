# 关键流程 (KeyFlows)

## 流程 1：SMS 登录

触发条件：学生用户通过手机号 + 验证码登录

```
Frontend          UserPortal         IdentitySvc       StudentSvc
   |                  |                   |                |
   | POST /api/auth/  |                   |                |
   |  send-sms-code   |                   |                |
   |----------------->|                   |                |
   |  {success:true}  |                   |                |
   |<-----------------|                   |                |
   |                  |                   |                |
   | POST /api/auth/  |                   |                |
   |  sms-login       |                   |                |
   |----------------->|                   |                |
   |                  | GetToken(sms)     |                |
   |                  |------------------>|                |
   |                  | TokenResponse     |                |
   |                  |<------------------|                |
   |                  |                   |                |
   |                  | GetStudentsBy     |                |
   |                  |  AccountId        |                |
   |                  |---------------------------------->|
   |                  |  StudentList      |                |
   |                  |<----------------------------------|
   |                  |                   |                |
   | LoginResponse    |                   |                |
   | (token+students) |                   |                |
   |<-----------------|                   |                |
```

关键点：
- Identity Service 失败 → 返回 502
- Student Service 查询失败 → 登录仍成功，`hasStudent: false`
- 前端根据 `hasStudent` 决定是否跳转学生选择页

## 流程 2：图片上传（两阶段）

触发条件：学生用户上传错题图片

```
Frontend          UserPortal         OSS              StudentSvc
   |                  |                |                   |
   | 1. POST /api/    |                |                   |
   |  image/upload-   |                |                   |
   |  part (file)     |                |                   |
   |----------------->|                |                   |
   |                  | UploadAsync    |                   |
   |                  | (staging)      |                   |
   |                  |--------------->|                   |
   |                  | ossPath        |                   |
   |                  |<---------------|                   |
   |  {partId,ossPath}|                |                   |
   |<-----------------|                |                   |
   |                  |                |                   |
   | 2. POST /api/    |                |                   |
   |  image/upload    |                |                   |
   |  (studentId,     |                |                   |
   |   partIds[])     |                |                   |
   |----------------->|                |                   |
   |                  | UploadImages   |                   |
   |                  |  ByPaths       |                   |
   |                  |---------------------------------->|
   |                  |                |  (StudentSvc      |
   |                  |                |   从 staging 移动  |
   |                  |                |   到正式路径)      |
   |                  | UploadResponse |                   |
   |                  |<----------------------------------|
   |  {success,       |                |                   |
   |   recordId,      |                |                   |
   |   duplicates[]}  |                |                   |
   |<-----------------|                |                   |
```

关键点：
- 阶段 1：前端逐张上传图片到 OSS staging 区域
- 阶段 2：前端提交所有 partId，User Portal 调用 Student Service 完成正式入库
- Student Service 负责从 staging 移动到正式路径、创建上传记录、触发 VL 分析
- 如果阶段 2 gRPC 调用失败，User Portal 尝试清理 staging 文件
- 支持重复图片检测（返回 duplicates 列表）

## 流程 3：图片查看（含缩略图）

触发条件：前端请求图片资源

```
Frontend          UserPortal         OSS           ThumbnailService
   |                  |                |                  |
   | GET /api/image?  |                |                  |
   |  path=xxx&       |                |                  |
   |  size=small      |                |                  |
   |----------------->|                |                  |
   |                  | ObjectExists   |                  |
   |                  |--------------->|                  |
   |                  | true           |                  |
   |                  |<---------------|                  |
   |                  |                |                  |
   |                  | DownloadAsync  |                  |
   |                  |--------------->|                  |
   |                  | Stream         |                  |
   |                  |<---------------|                  |
   |                  |                |                  |
   |                  | GenerateThumb  |                  |
   |                  | (if not Full)  |                  |
   |                  |---------------------------------->|
   |                  |  (cached?)     |                  |
   |                  |<----------------------------------|
   |                  |                |                  |
   | Image bytes      |                |                  |
   | (Cache-Control:  |                |                  |
   |  max-age=3600/   |                |                  |
   |  7200)           |                |                  |
   |<-----------------|                |                  |
```

关键点：
- `size=full` 直接返回原图，缓存 1 小时
- 其他尺寸由 ThumbnailService 生成，缓存 2 小时（滑动过期）
- 缩略图尺寸：Small=100px, Thumbnail=200px, Medium=800px
- 路径安全校验：禁止 `..`、绝对路径

## 流程 4：错题列表查询

触发条件：学生用户查看错题列表

```
Frontend          UserPortal         MistakeSvc
   |                  |                |
   | GET /api/mistake/|                |
   |  list?studentId= |                |
   |  &page=1&        |                |
   |  pageSize=10     |                |
   |----------------->|                |
   |                  | GetMistake     |
   |                  |  ItemList      |
   |                  |--------------->|
   |                  | PageResult     |
   |                  |<---------------|
   |                  |                |
   | (映射枚举名称,   |                |
   |  构建图片URL)    |                |
   |                  |                |
   | MistakeListResp  |                |
   |<-----------------|                |
```

关键点：
- 仅查询 `ReviewStatus=Confirmed` 的错题
- User Portal 负责将枚举值映射为中文名称（通过 Mappings 工具类）
- 图片 URL 由 User Portal 拼接为 `/api/image?path=...&size=...`

## 流程 5：教师身份检查

触发条件：已登录用户检查是否具有教师身份

```
Frontend          UserPortal         TeacherPortal
   |                  |                |
   | GET /api/auth/   |                |
   |  check-teacher   |                |
   |----------------->|                |
   |                  | GET /api/auth/ |
   |                  |  check-teacher |
   |                  |  (X-Admin-Key) |
   |                  |--------------->|
   |                  | {isTeacher}    |
   |                  |<---------------|
   | {isTeacher}      |                |
   |<-----------------|                |
```

关键点：
- 使用 `X-Admin-Key` 头认证内部调用
- Teacher Portal 不可用时降级为 `isTeacher: false`
- AdminApiKey 为空时直接返回 `isTeacher: false`
