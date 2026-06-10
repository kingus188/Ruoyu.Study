# 外部系统集成索引

本目录记录 User Portal 与外部系统的交互详情。

## 集成点概览

| 外部系统 | 协议 | 方向 | 主要交互 | 详细文档 |
|----------|------|------|----------|----------|
| Identity Service | gRPC | 出 | SMS 登录、Token 获取 | [Integration.md](../overview/Integration.md) INT-01 |
| Student Service (Management) | gRPC | 出 | 学生列表、默认学生 | [Integration.md](../overview/Integration.md) INT-02/03 |
| Student Service (Learning) | gRPC | 出 | 图片上传、上传记录 | [Integration.md](../overview/Integration.md) INT-04~10 |
| Mistake Service | gRPC | 出 | 错题查询/删除 | [Integration.md](../overview/Integration.md) INT-11~13 |
| Teacher Portal | HTTP | 出 | 教师身份检查 | [Integration.md](../overview/Integration.md) INT-14 |
| OSS | S3 API / 本地 FS | 出 | 图片存储与读取 | [Integration.md](../overview/Integration.md) INT-15 |
| Vue 3 Frontend | HTTP REST | 入 | 前端请求入口 | [Integration.md](../overview/Integration.md) INT-16 |

## 集成详情

所有集成接口的完整矩阵、失败语义和配置参数集中在 [Integration.md](../overview/Integration.md) 维护，本目录不重复维护。

各集成点的功能级详情（接口签名、调用链、错误处理）见对应功能点的 03-DESIGN.md：
- Identity Service 交互 → [Auth/SmsLogin/03-DESIGN.md](../modules/Auth/SmsLogin/03-DESIGN.md)
- Student Management 交互 → [Student/DefaultStudent/03-DESIGN.md](../modules/Student/DefaultStudent/03-DESIGN.md)
- Student Learning 交互 → [Image/ImageUpload/03-DESIGN.md](../modules/Image/ImageUpload/03-DESIGN.md)、[UploadRecord/UploadRecordManagement/03-DESIGN.md](../modules/UploadRecord/UploadRecordManagement/03-DESIGN.md)
- Mistake Service 交互 → [Mistake/MistakeManagement/03-DESIGN.md](../modules/Mistake/MistakeManagement/03-DESIGN.md)
- Teacher Portal 交互 → [Auth/TeacherCheck/03-DESIGN.md](../modules/Auth/TeacherCheck/03-DESIGN.md)
- OSS 交互 → [Image/ImageUpload/03-DESIGN.md](../modules/Image/ImageUpload/03-DESIGN.md)、[Image/ImageServing/03-DESIGN.md](../modules/Image/ImageServing/03-DESIGN.md)
