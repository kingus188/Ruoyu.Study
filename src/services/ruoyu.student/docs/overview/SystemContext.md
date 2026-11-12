# ruoyu.student 系统上下文

## 服务定位

`ruoyu.student` 是学生域后端服务，负责承载学生主数据、学生与 Identity 账户映射、开放学科、图片上传记录、图片指纹，以及与图片分析链路相关的学生侧数据。

它不是前端，也不是错题服务本身，而是学生域数据与上传生命周期的主责服务。

## 当前系统位置

```text
user_portal ------\
teacher_portal -----> ruoyu.student -----> ruoyu.mistake
                       |       |                |
                        |       |                v
                        |       |          PostgreSQL
                        |       |
                        |       +-------> ruoyu.homework
                        |                |
                        v                v
                  PostgreSQL        PostgreSQL
                        |
                        v
                   OSS / SeaweedFS
                        |
                        v
                    VL Provider
```

## 上游调用方

### user_portal

- 通过 `StudentManagementGrpcService` 查询当前 Identity 账户关联的学生列表
- 通过 `StudentLearningGrpcService` 创建图片上传记录、查询上传记录、触发学生侧上传链路
- 典型用途：
  - 登录后获取可切换学生
  - 学生上传图片
  - 学生查看和管理自己的上传记录

### teacher_portal

- 通过 `StudentManagementGrpcService` 获取教师可操作学生上下文
- 通过 `StudentLearningGrpcService` 获取与错题处理相关的学生侧上传信息
- 典型用途：
  - 登录后确定当前教师可见的学生
  - 错题审核链路中回看上传来源

### user_portal 管理端（Portal 管理端，ADR-0030）

- 原由已停用的 Ruoyu.Admin 发起的管理调用，现由 User Portal 管理端（`/console/`）发出
- 通过管理端接口维护学生档案、Identity 账户绑定、开放学科与上传记录
- 典型用途：
  - 创建和维护学生资料
  - 查看上传记录
  - 管理开放学科

## 下游依赖

### ruoyu.mistake

> 注：`ruoyu.mistake` 已迁出为外部仓库 [Emenda](https://github.com/philfanzhou/Emenda)（[ADR-0031](../../../../../docs/adr/0031-retire-mistake-to-emenda.md)）；Mistake Learning 上下文由该仓库维护，Student 侧代码不变。以下描述保持原文。

- `ruoyu.student` 在 VL 分析或上传分组完成后，会调用 `ruoyu.mistake` 的 `SubmitMistakeUpload`
- 作用：把学生上传图片按组提交给错题服务创建 `mistake_item`

### ruoyu.homework

- `ruoyu.student` 在上传分组完成后，可通过 `GrpcUploadDispatcher` 分发到 `ruoyu.homework`
- 作用：把图片分组结果提交给作业服务创建作业条目
- 分发失败不阻断错题提交链路

### OSS / SeaweedFS

- `ruoyu.student` 通过 `IOssService` 管理学生上传图片
- 作用：
  - 保存上传图片
  - 读取图片供 VL 分析
  - 删除或迁移图片

### VL Provider

- `ruoyu.student` 的上传分析链路会调用 VL 模型提供方
- 当前职责：
  - 对图片做分组（建议不超过 9 张，为 VL 分析能力边界）
  - 给出学科、年级等辅助判断

### PostgreSQL

- `ruoyu.student` 的主数据落在本服务数据库中
- 主要包括：
  - 学生档案
  - Identity 账户映射
  - 开放学科
  - 上传记录
  - 图片指纹

## 与 Identity 的关系

`ruoyu.student` 逻辑上依赖 `SignaCore` 的账户标识，但它不是 Identity 的替代品。

- Identity 主责：
  - 用户账户
  - 登录态
  - 用户名、密码、认证信息
- student 主责：
  - 记录"哪个 Identity 账户对应哪个学生"
  - 提供学生上下文切换与学生侧主数据

注意：

- `ruoyu.student` 存的是 `identity_account_id`
- 用户名、认证、会话不归 `ruoyu.student` 持有
- 账户真实性通常由上游 portal 或 Identity 服务本身保证

## 设计边界

### 本服务负责

- 学生主数据
- 学生与 Identity 账户映射
- 开放学科
- 学生上传记录生命周期
- 上传图片指纹去重
- 学生侧图片分析触发

### 本服务不负责

- 用户认证与登录
- 错题业务主数据
- 错题审核状态
- Portal 页面与 BFF 展示逻辑
- OSS 基础设施实现细节
- VL 模型平台本身

## 阅读顺序

- 看协议边界： [Integration.md](./Integration.md)
- 看关键时序： [KeyFlows.md](./KeyFlows.md)
- 看数据归属： [DataOwnership.md](./DataOwnership.md)
