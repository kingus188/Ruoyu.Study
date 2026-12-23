# ADR-0036：同一学生的聊天与错题共享原图

- 状态：Accepted（设计决定，不表示现网已启用）
- 范围：Student、User Portal、外部 ai-tutor 和 Emenda。补充 [ADR-0029](0029-student-scoped-ai-tutor-state.md)，不恢复 [ADR-0031](0031-retire-mistake-to-emenda.md) 已退役的来源交接链路。

按会话去重只能减少聊天库内的副本。同一学生在聊天中发图、又在 Emenda 的试卷入口上传同一张图时，两条业务记录可以复用一份原始字节，无须从聊天创建错题。

## 决定

Student 管受管原图的字节和稳定标识，同一学生、相同原始字节只需要一个正式 OSS 对象。不跨学生去重；裁剪、缩放或重新编码得到的图片不是同一份原图。会话、执行与恢复由 ai-tutor 管；错题及其审核、裁剪由 Emenda 管；Portal 验证登录账号与学生关联，不保存第三份图。

登记原图和提交试卷是两件事。聊天只持有原图；即使用户要求「保存错题」，也不经过 Portal 写错题、不创建或追加 Student 的历史上传记录。新试卷走 Emenda 的正式入口；历史上传记录仍按主线契约查询和清理，不成为原图写入的兼容入口。消费方只解除自己的持有关系，不能覆盖、移动或删除共享对象。`imageId`、哈希、OSS 路径都不是授权凭据。服务端核对学生、持有者类型、业务记录和当前操作权限后才返回原图。独立部署及无归属聊天沿用原协议，不虚构学生身份。

## 生命周期与切换

- 对学生白名单启用写入。Student 的受管读写、Portal 的授权转发、ai-tutor 的引用读取与 Emenda 的受保护来源必须先配套。退出白名单只停止新写，不得撤销已存在记录所需的读能力。
- 只有在学生服务确认对象可读、合法持有关系已建立后，消费方才保存原图引用。跨库失败宁可暂时多保留，也不能把“上次请求超时”解释成“没有引用”并删图。
- The Portal and AI Tutor do not allow conversation deletion. References from conversations hidden by earlier versions remain in place. Zero-reference garbage collection and retroactive retention changes remain out of scope. Upload and mistake records follow their own lifecycles. Backups, staged uploads and derived images do not count as separate originals.
- 生产切换前分别备份数据库和对象，核对旧对象的全部持有者。历史迁移需要同一学生、同一会话的已核实持有关系；仅有相同哈希不能将对象挂到该学生名下。产生新格式后，回滚目标必须能读旧内联图与新引用。

The [cross-process probe](../../tests/integration/scripts/shared-originals/run.py) uses a model stub, an isolated PostgreSQL database for references and temporary image storage. It checks that rejected deletion requests leave both conversations and their original images accessible. For retention of images from previously hidden conversations, see [PD-018](../pending-decisions.md#pd-018-清空聊天后的受管原图保留期).
