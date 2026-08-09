# ADR-0006: 作业批注以 JSON Revision 为权威数据

- 状态：Superseded by [ADR-0007](./0007-homework-annotation-current-document.md)
- 日期：2026-08-09
- 修订：取代 ADR-0005 第 7 条中的“每次保存生成批改渲染图”部分；学生原图转正与引用主责决定保持不变。
- 后续修订：ADR-0007 保留“原图 + JSON”为权威数据的方向，但取消追加式 Revision、批阅次数和历史渲染图兼容字段。

## 背景

教师批改由浏览器在学生原图上叠加画笔、勾和文字。旧流程在每次保存时还会把原图与批注合成为 JPEG，经 Teacher BFF 和 Student OSS 写代理上传，再由 Homework 保存 JPEG 路径与批注 JSON。这使保存耗时和对象数量随 Revision 数增长，而后续继续编辑实际仍依赖 JSON，不依赖合成图片。

## 决策

1. `homework_detail.image_paths` 中的学生原图是批注唯一永久图片源，批改流程不得覆盖或复制原图。
2. Annotation Revision 的完整 `document_json` 是批注状态的权威数据；每次保存和回退只追加 JSON Revision，并使用 `baseRevisionNumber` 做乐观并发校验。
3. Teacher Web 在编辑器和作业详情中读取“学生原图 + 当前 JSON”并通过 Canvas 渲染，不在同步保存链路生成或上传 JPEG。
4. Teacher BFF 保存接口只接收批注描述数据，校验教师身份和原图归属后转发 Homework；不再调用 Student 的批改图暂存、转正和补偿删除接口。
5. `rendered_image_path` 作为历史兼容字段改为可空。新 Revision 一律写入 `NULL`；既有批改 JPEG 暂时保留并继续进入 OSS 引用审计，后续删除必须采用独立、受控的数据清理流程。
6. 如未来出现下载、分享或非 Canvas 客户端需求，可从指定原图和 Revision 按需生成派生图片；派生图片是可重建缓存，不得成为批注权威数据，也不得阻塞 JSON 保存。

## 结果

- 保存请求只传输 JSON，不再进行大图编码、上传和对象转正。
- 学生提交三张原图时，新批改流程无论保存多少次都不新增永久业务图片，只增加 JSON Revision。
- 已保存元素保持可选择、移动、缩放、删除和回退。
- 所有展示端必须实现相同的 Annotation Document 渲染规则；文档版本变更需保持向后兼容。
- 历史 JPEG 不在本次变更中自动删除，避免部署时执行不可恢复的数据清理。
