# Integration

本目录用于描述 `ruoyu.student` 与外部系统交互的功能块和功能点。

组织方式：

- 第一层：功能块
- 第二层：功能点
- 每个功能点固定使用 6 份文档：
  - `01-FEATURE.md`
  - `02-SPEC.md`
  - `03-DESIGN.md`
  - `04-TASKS.md`
  - `05-TESTS.md`
  - `06-CONVENTIONS.md`

当前已落的样板功能点：

- `Mistake/SubmitMistakeUpload`
- `Mistake/RemoveImagesFromRecord`
- `Portals/UserPortalImageUpload`

使用原则：

- 顶层 [SystemContext.md](../SystemContext.md) 负责全局视角
- 顶层 [Integration.md](../Integration.md) 负责集成总表
- 本目录负责把每个外部交互点单独落细，做到可实现、可测试、可维护
