# AdminPortalUploadRecordManagement — 约定

## 命名约定

- 功能块名：`Portals`
- 功能点名：`AdminPortalUploadRecordManagement`
- 方向始终标注为 `admin_portal -> student`

## 交互约定

- admin_portal 负责管理员认证
- 手动 VL 分析仅调试用途，不提交错题
- uploads bucket 受保护，不能直接删除
- OSS 移动采用先复制后删除

## 日志约定

- 所有 OSS 操作记录操作者和目标路径
- VL 分析记录 record_id 和分析结果摘要
- 不记录图片二进制内容
