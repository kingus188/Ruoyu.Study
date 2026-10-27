# ADR 0022: 听课记录由 Student 保存

New browser statistics and per-pass content time are governed by [ADR-0025](./0025-server-learning-calendar.md). This ADR remains the legacy elapsed-time storage contract; legacy rows are excluded from the new calendar.

- 状态：Accepted
- 日期：2026-10-25

## 背景

学生在“日常 → 听课文”收听 Doctheca 提供的课文录音（[ADR-0021](./0021-textbook-audio-from-doctheca.md)）。后续数据分析需要知道每个学生听了哪本书的哪个 Unit 或 Section、实际听了多久，并排除“点进来十几秒就走”、快速切换录音这类假动作。书、Unit、Section 与录音都由 Doctheca 管理，名称和结构可能在之后改动。

## 决策

**数据归属。** 听课记录是学生的学习数据，与背单词的作答、复习记录一样保存在 Student 数据库的 `textbook_listening_session` 表中，随学生档案级联删除。Doctheca 只管内容，不保存学习记录。写入链路沿用 ADR-0021：浏览器 → User Portal BFF（登录与学生关联）→ Student。

**记录粒度。** 每开始播放一条录音就是一条记录，ID 由浏览器生成；同一次进入听课文（同一学生）的记录共享 `visit_id`。记录同时保存 Doctheca 的书、所选课文节点、录音所在节点与录音 ID，以及书名、课文路径、层级名和文件名的快照。快照由 Student 在第一次上报时向 Doctheca 查询并核对（录音属于该节点、该节点是所选课文本身或其子孙、节点属于该书）后写入，不采用浏览器提交的名称。之后 Doctheca 改名或调整结构，历史记录保持当时的名称，仍可按 ID 关联。

**计时。** 只计实际播放：浏览器按媒体进度的实际推进量累计，拖动跳过、暂停、加载和停留页面不计；倍速时按实际花费的时间计；单曲循环持续累加。播放中每 30 秒、以及暂停、换曲、播完、离开页面或切到后台时上报累计值（离开时使用 `keepalive`）。服务端只保留更大的累计值，首次上报最多接受 15 秒，之后的累计值不超过记录开始以来的真实时长加 5 秒容差，防止伪造夸大。

**有效收听。** 原始记录全部保存，有效性由视图 `textbook_listening_effective_session` 计算：同一次进入累计实际播放不足 30 秒的全部无效；单条录音播放不足 5 秒（快速切换）也无效。规则调整时可以按新规则重新统计。

## 后果

- 新增一张表、一个视图和 Student/BFF 各一个上报路由；本次不提供统计报表、教师查看界面或数据保留期限，这些在后续数据分析需求中决定。
- 首次上报需要调用 Doctheca 三次（节点录音、结构树、文档列表）；Doctheca 不可用时这次收听不入库，播放不受影响，后续上报会再次尝试创建。
- 上报失败从不打断播放；浏览器关闭时的最后一次上报可能丢失，最多损失最近不足 30 秒的累计值。
- 回滚：旧镜像不会写入新表；表和视图可保留。执行迁移 Down 会删除全部听课记录，须先停写备份。
