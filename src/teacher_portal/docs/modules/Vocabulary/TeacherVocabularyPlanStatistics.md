# 教师查看计划进度与打卡统计

日期统一由服务端按北京时间计算；请求中的时区只保留兼容校验，不改变日期、统计窗口或打卡口径。已有打卡日期不重写，见 [ADR-0025](../../../../../docs/adr/0025-server-learning-calendar.md)。

作业本当前页的背单词卡片、计划详情和背单词概览当前计划区显示 Student 的真实进度、打卡及跨计划已学词数。统计口径唯一引用 [Student PlanStats](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/PlanStats.md) 和 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)。Portal 不计算领域计数、不写计划日、不把背单词作业改成签到。

## HTTP 与权限

`POST /api/admin/vocabulary/plans/stats?studentId=GUID`，JSON：`{"planIds":["GUID"],"tzOffsetMinutes":0}`。

- 使用现有教师身份、英语学科3、管辖学生三步只读授权。未认证401；身份/英语/学生权限拒绝403；身份依赖异常固定503。拒绝时不调用词汇服务，取消继续传播。
- studentId 必须唯一（含大小写重复）、非空GUID。JSON必须对象；同名或大小写冲突字段拒绝；planIds原数组1..100，重复占限，字符串非空GUID，规范去重保序；offset默认0、整数-720..840。非法400固定提示。未知actor/teacherId/额外字段不参与授权或出站。
- 先用 Student `plans/batch-get` 获取全部存在计划的ID与归属，核对请求集合/唯一/有效owner；任何外学生计划403且不调用stats，形状/未知ID/重复/损坏owner503。缺失ID允许后续missing。
- 再调用 Student `plans/stats`：返回必须精确覆盖请求唯一ID全集；存在项owner必须选中学生且已在前一步授权集合，删除竞态允许missing，前次缺失后新出现存在计划503。只返回PlanStats列明字段；missing项仅planId/missing。数字计数及枚举、布尔、非负有限比例校验，不夹到100%。
- 两次下游只发送规范ID与offset，沿用 `StudentService:Url`，不携浏览器JWT、Identity凭据。只有HTTP200且success=true与正确DTO成功；合法400/403/404及词库503保留状态和固定中文提示，其余状态/畸形/网络/超时固定503，原始错误、SQL、题目/选项/答案与未知字段不透传。

## 页面与请求生命周期

RecordList 从真实 Homework 外层请求开始传signal，经过计划参数与一次批量stats补充，整个链共用学生/学科/分类/页码/请求代次。无VocabularyPlan或没有planId时不发统计；普通作业仍打开批阅详情，周期打卡仍打开进度详情。

卡片、详情和概览显示状态（进行中；进行中且学习进度达到 100% 为“新词已学完 · 复习中”；历史 Completed 为“已完成”；Ended 为“已结束”）、learned/total、learningProgress、checkInDays/elapsedDays、checkInRate及“已在其他计划中学过N个”。零分母与超过100%的比例保留服务真实值；不存在明确“计划不存在”，失败明确“统计暂不可用”并可重试，同学生临时失败保留先前快照并标未刷新，403/404清空对应统计，不造零。

切学生/退出/关闭详情/卸载立即取消并清空；新请求使旧代次失效，即使传输忽略abort也拒绝迟到。RecordList共同认证watch注销不再发无token请求，401/无token不产生未处理错误；未知列表故障显示明确错误与重试。详情计划读取有独立代次，取消/清空不会恢复旧计划。指派、修改、结束、撤销后的卡片及打开的概览只读刷新，现有编排协议保持。

支持 `/teacher/` 子目录；无新路由、依赖、数据库迁移、配置或凭据。两阶段观察不提供分布式原子快照；回滚撤除此入口/投影，Student/Homework历史保持主责。

## 验证入口

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release
```

`Tests/VocabularyPlanStatsBoundaryTests.cs` 使用真实BFF HTTP与进程内Student handler，覆盖权限、严格输入、出站、两阶段归属/集合/竞态、形状/白名单/固定失败与取消；原编排回归同时运行，不需外部PG/S3。

Teacher frontend执行 `npm ci && npm run build`；仓库根 `node --test tests/frontend/teacher-vocabulary-progress.test.cjs tests/frontend/teacher-vocabulary-overview.test.cjs tests/frontend/teacher-vocabulary-error-prone.test.cjs tests/frontend/teacher-vocabulary-catalog.test.cjs tests/frontend/portal-login.test.cjs`（登录测试需学生端npm ci）。受控实际dist手机/桌面入口见[前端验证说明](../../../../../tests/frontend/README.md#教师计划进度与打卡统计)，真实部署的父级整体演示另行验收。
