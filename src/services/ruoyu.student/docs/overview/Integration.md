# ruoyu.student 集成关系

> **历史消费方说明**：原 `Ruoyu.Admin`（Admin Portal）曾按 [ADR-0010](../../../../../docs/adr/0010-extract-ruoyu-admin.md) 迁出为独立仓库，并已按 [ADR-0030](../../../../../docs/adr/0030-portal-hosted-administration.md) 停用：其学生档案、Account Mapping、开放学科与上传记录管理调用改由 User Portal 管理端（[AdminConsole](../../../../user_portal/docs/modules/AdminConsole.md)）发出，存储审计引用快照等其余调用已无调用方。**本文件描述的端点契约仍由本服务主责。**
>
> **协议描述已过期**：本文中以 gRPC 描述的交互在实际实现中已改为 HTTP/JSON，gRPC 已整体移除。这是迁出前就已存在的文档漂移，尚未逐条重新核对；当前实现事实以本服务的 `Controllers/` 与路由配置为准。


## 总览

本文件只描述 `ruoyu.student` 与其他服务或外部依赖之间的边界，不描述服务内部实现细节。

如果要按"功能块 / 功能点"的方式查看这些交互，请继续阅读：

- [Integration/README.md](../Integration/README.md)
- [Integration/Mistake/README.md](../Integration/Mistake/README.md)
- [Integration/Homework/README.md](../Integration/Homework/README.md)
- [Integration/Portals/README.md](../Integration/Portals/README.md)
- [Integration/Identity/README.md](../Integration/Identity/README.md)
- [Integration/Oss/README.md](../Integration/Oss/README.md)

## 依赖矩阵

| 对象 | 方向 | 协议/方式 | `ruoyu.student` 承担的职责 | 关键注意点 |
|------|------|-----------|----------------------------|------------|
| `user_portal` | 上游 -> student | gRPC | 提供学生列表、默认学生、上传记录与图片上传能力；提供图片暂存（StageImage）和预签名 URL（GetPresignedUrl）；登录页激励语（见下）；管理端（`/console/`，ADR-0030）经 `ConsoleStudentClient` 调用学生档案、Account Mapping、开放学科与上传记录管理接口 | portal 负责用户会话，student 不负责登录 |
| `teacher_portal` | 上游 -> student | gRPC | 提供教师链路中需要的学生上下文与上传侧数据；提供预签名 URL（GetPresignedUrl） | teacher 侧展示与审核不归 student |
| `SignaCore` | 逻辑依赖 | 账户 ID 引用 | student 保存和使用 identity_account_id | student 不拥有用户认证数据 |
| `Emenda`（外部仓库，原 `ruoyu.mistake`，ADR-0031） | student -> 下游 | HTTP | 轮询采集 Processing 上传记录；Student 被动提供 scan/remove-processed/returned 端点 | 错题条目主数据归 Emenda |
| `Emenda`（外部仓库） | 下游 -> student | HTTP + RS256 服务身份（ADR-0014） | 以 ADR-0014 服务令牌调用轮询采集、移除已处理图片、退回记录与来源快照/交接端点 | 调用失败要容错，避免影响整体审核完成 |
| `ruoyu.homework` | student -> 下游 | gRPC | 分发上传分组结果创建作业条目 | 作业条目主数据归 homework；分发失败不阻断错题链路 |
| OSS / SeaweedFS | student -> 下游 | `IOssService` | 存取、删除、迁移学生上传图片 | 对象存储是基础设施，不是业务主数据 |
| VL Provider | student -> 下游 | HTTP | 对上传图片做分析分组 | 分析失败应可回退到人工分配或失败态 |
| `user_portal` | 上游 -> student | HTTP | 登录页激励语：匿名随机读取一句启用的激励语，管理端增删、启停与 AI 候选（[Login Quotes](../modules/LoginQuotes.md)） | 这些内部路由与 Student 其他管理路由一样在内网匿名；`generate` 会消耗 AI 额度 |
| OpenAI 兼容 AI 服务 | student -> 下游 | HTTP | 生成登录页激励语候选（可选 `LoginQuoteAi`） | 未配置时只能手动添加；单次最长约 25 秒 |
| StructaDoc（外部仓库） | student -> 下游 | HTTP + scoped API key | 生词本拍照导入的非归档图片文字识别 `POST /api/v1/image/recognize`（[Notebook](../modules/VocabularyLearning/Notebook.md#photo-import)，默认关闭） | 照片只在请求内传递、双方都不存档；不可用时拍照导入返回 503，手动加词不受影响 |
| OpenAI 兼容 AI 服务（拍照导入） | student -> 下游 | HTTP | 把识别文字整理成词条并判断与词库释义是否同义（`VocabularyPhotoImportAi`，随拍照导入开启） | 只发识别文字与词库释义，不发图片和学生身份；失败时整次预览 503，不跳过核对 |
| PostgreSQL | student -> 下游 | EF Core / SQL | 保存本服务主数据 | 不应把 mistake 主数据混入 student 库 |

## 主要 gRPC 边界

### 1. Portal -> StudentManagementGrpcService（管理端服务：面向 Portal 管理端）

典型能力：

- 创建学生
- 更新学生
- 查询学生
- 管理 Identity 账户绑定
- 管理默认学生
- 管理开放学科

边界：

- Portal 负责把当前登录账户上下文转换成业务操作
- `student` 只处理学生域数据，不处理浏览器登录态
- 本服务仅供 Portal 管理端（User Portal 管理端，ADR-0030；原消费方 Ruoyu.Admin 已停用）调用，不面向终端用户

### 2. Portal -> StudentLearningGrpcService（学习端服务：面向 user_portal、teacher_portal 和 mistake 服务）

典型能力：

- 上传图片路径
- 查询上传记录
- 管理上传记录状态
- 移除上传记录中的图片
- **StageImage**：BFF 层图片暂存上传（替代 BFF 直接操作 OSS）
- **GetPresignedUrl**：生成预签名 URL（替代 BFF 直接下载图片）；支持缩略图生成（当 `size` 参数不为空且不为 `full` 时触发）
  - 尺寸映射：`full`=原图, `medium`=800px, `small`=400px, `thumbnail`=200px
  - 缩放模式：`ResizeMode.Max`（保持宽高比，长边不超过指定像素）
  - 缩略图与原图同目录，路径格式 `{dirname}/{stem}_{size}.jpg`（示例：原图 `uploads/2025/06/14/abc/image.jpg` → 缩略图 `uploads/2025/06/14/abc/image_small.jpg`）
  - 缓存命中：直接返回预签名 URL
  - 缓存未命中：下载原图 → Common GuardedImageDecoder 缩放 → 上传到 OSS → 返回预签名 URL
  - 降级策略：缩略图生成失败时返回原图 URL + Warning 日志
  - 路径前缀校验：仅允许 `uploads/` 和 `mistakes/`
- **MigrateImagesToMistake**：将 uploads/ 路径图片迁移到 mistakes/（供 Mistake 服务调用）

边界：

- Portal 负责文件接入、页面展示和用户交互
- `student` 负责学生侧图片容器、状态和去重
- `student` 作为 OSS 代理，BFF 层不持有 OSS 凭证
- 本服务面向 user_portal、teacher_portal 和 mistake 服务

### 3. Student -> Mistake

典型能力：

- `SubmitMistakeUpload`

职责分工：

- `student` 把图片分组、学生 ID、学科、年级、来源上传记录 ID 交给 `mistake`
- `mistake` 负责创建 `mistake_item`、审核、后续业务流转

### 4. Mistake -> Student

典型能力：

- `RemoveImagesFromRecord`

职责分工：

- `mistake` 在审核或清理完成后，通知 `student` 从上传记录中移除已消费图片
- `student` 根据剩余图片数决定更新记录还是删除整条记录

### 5. Student -> Homework

典型能力：

- `CreateHomework`

职责分工：

- `student` 把图片分组、学生 ID、学科、年级交给 `homework`
- `homework` 负责创建作业条目
- 分发失败不阻断错题提交链路，仅记录日志

### 6. Identity 账户映射（逻辑依赖）

典型能力：

- `GetStudentsByIdentityAccountId`
- `GetIdentityAccountsByStudentId`
- `LinkIdentityAccountToStudent`
- `UnlinkIdentityAccountFromStudent`
- `SetDefaultStudent`

职责分工：

- `student` 持有 `identity_account_id` 与学生的映射关系
- `student` 不调用 Identity API，不持有认证数据
- 账户真实性由上游 portal 或 Identity 保证

## 一致性要求

### 上传记录与错题条目

- `student` 负责上传记录与图片容器
- `mistake` 负责错题条目
- 两边通过 `source_upload_id` 和图片路径关联，不做跨库双写

### Identity 账户与学生关系

- 账户信息主数据归 Identity
- 账户与学生的映射关系归 `student`
- 用户名、密码、认证状态不能从 `student` 反推为主数据

### OSS 文件与业务记录

- OSS 只保存对象
- 上传记录、图片指纹、删除语义归 `student`
- 清 OSS 文件不能替代清业务记录，反之亦然

## 失败语义

| 场景 | 推荐语义 |
|------|----------|
| Portal 调 student 参数非法 | 直接返回 `InvalidArgument` |
| Student 调 Mistake 失败 | 记录失败并由 Worker 或人工重试，不应把 portal 线程永久阻塞 |
| Mistake 回调 Student 清理失败 | 记录错误并允许后续补偿，不应让整批审核结果回滚 |
| VL 分析失败 | 进入失败态或人工处理分支，不应破坏原始上传记录 |
| OSS 删除失败 | 业务记录与指纹清理需有补偿策略，避免悬挂文件 |

## 兼容性要求

- student proto 对 portal 和 mistake 都是公开契约
- 新增字段优先追加，不应重排既有字段号
- Portal 与 mistake 升级时要兼容 student 的当前 proto 版本
- 学生域 ID、上传记录 ID、Identity 账户 ID 的语义不能在不同服务中各自重定义
