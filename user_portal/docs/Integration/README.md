# 外部系统集成索引

本目录记录 User Portal 与外部系统的交互信息。

## 本目录的定位

本目录是**导航索引**，不重复维护集成矩阵。集成事实分布在两个层级：

- **全局集成矩阵**（接口清单、失败语义、gRPC 配置）→ [overview/Integration.md](../overview/Integration.md)
- **功能级集成细节**（接口签名、调用链、错误处理）→ 各功能点的 03-DESIGN.md

## 集成点概览

| 外部系统 | 协议 | 方向 | 主要交互 | 全局矩阵 | 功能级详情 |
|----------|------|------|----------|----------|-----------|
| Identity Service | gRPC | 出 | SMS 登录、Token 获取 | [INT-01](../overview/Integration.md) | [Auth/SmsLogin/03-DESIGN.md](../modules/Auth/SmsLogin/03-DESIGN.md) |
| Student Service (Management) | gRPC | 出 | 学生列表、默认学生 | [INT-02/03](../overview/Integration.md) | [Student/DefaultStudent/03-DESIGN.md](../modules/Student/DefaultStudent/03-DESIGN.md) |
| Student Service (Learning) | gRPC | 出 | 图片上传、上传记录 | [INT-04~10](../overview/Integration.md) | [Image/ImageUpload/03-DESIGN.md](../modules/Image/ImageUpload/03-DESIGN.md)、[UploadRecord/UploadRecordManagement/03-DESIGN.md](../modules/UploadRecord/UploadRecordManagement/03-DESIGN.md) |
| Mistake Service | gRPC | 出 | 错题查询/删除 | [INT-11~13](../overview/Integration.md) | [Mistake/MistakeManagement/03-DESIGN.md](../modules/Mistake/MistakeManagement/03-DESIGN.md) |
| Teacher Portal | HTTP | 出 | 教师身份检查 | [INT-14](../overview/Integration.md) | [Auth/TeacherCheck/03-DESIGN.md](../modules/Auth/TeacherCheck/03-DESIGN.md) |
| OSS | S3 API / 本地 FS | 出 | 图片存储与读取 | [INT-15](../overview/Integration.md) | [Image/ImageUpload/03-DESIGN.md](../modules/Image/ImageUpload/03-DESIGN.md)、[Image/ImageServing/03-DESIGN.md](../modules/Image/ImageServing/03-DESIGN.md) |
| Vue 3 Frontend | HTTP REST | 入 | 前端请求入口 | [INT-16](../overview/Integration.md) | — |
