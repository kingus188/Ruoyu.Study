# OssImageStorage

## 功能名称和一句话概括

OssImageStorage — `ruoyu.student` 通过 `IOssService` 管理学生上传图片在 OSS / SeaweedFS 中的存取、删除和迁移。

## 所属功能块

- 功能块：`Integration / Oss`
- 方向：`student -> OSS`

## 核心用户故事

1. **上传图片持久化**：作为上传链路，学生上传的图片需要持久化到 OSS，确保数据不丢失。
2. **图片生命周期管理**：作为系统，上传图片在审核消费后需要被清理，过期记录的图片需要定期删除。
3. **OSS 对象维护**：作为管理员，我需要查看和清理 OSS 中的僵尸文件。

## 关键验收条件摘要

- AC-1：student 通过 IOssService 接口与 OSS 交互，不直接依赖具体实现
- AC-2：上传图片保存到 uploads bucket
- AC-3：VL 分析时从 OSS 下载图片
- AC-4：审核完成后删除已消费图片
- AC-5：FingerprintCleanupWorker 定期清理过期记录和 OSS 文件
- AC-6：uploads bucket 的对象可通过 `DeleteOssObject` 删除（当前实现未做 bucket 级保护）

## 范围外

- 不实现 OSS 基础设施本身
- 不实现 OSS 的备份和恢复策略
- 不实现跨区域复制
- 不实现 OSS 访问权限的细粒度控制

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
