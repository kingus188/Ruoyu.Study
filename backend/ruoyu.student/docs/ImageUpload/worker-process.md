# 图片上传管理 - 处理流程文档

## 1. 上传流程

1. 学生上传图片
2. 检查指纹是否存在
3. 创建上传记录，状态 Pending
4. 入队分析
5. VL 分析 Worker 处理

## 2. 状态流转

Pending -> Processing -> Completed/Failed
