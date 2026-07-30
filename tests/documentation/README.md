# 文档治理检查

本目录保存仓库级文档治理检查、测试与历史基线。

## 使用

```bash
# 运行仓库检查
python3 tests/documentation/check_docs.py

# 运行 checker 单元测试
python3 tests/documentation/test_check_docs.py

# 仅运行提交前文档检查
./tests/integration/scripts/pre-commit.sh --docs-only
```

检查覆盖：

- Markdown 相对文件、目录和图片目标；
- `PROJECT.md` 微服务/BFF 数量、项目路径和文档入口；
- `CONTEXT-MAP.md` 引用；
- ADR 编号重复；
- `docs/pending-decisions.md` 与 `HumanReview.md` 生命周期；
- 新增或恢复历史六件套。

## 历史基线

[`baseline.json`](./baseline.json) 只允许当前已知的失效链接和历史六件套。实际扫描结果必须与基线精确一致，因此历史问题修复或六件套迁移后也必须同步收紧基线。

```bash
python3 tests/documentation/check_docs.py --refresh-baseline
```

刷新基线前必须审查失败和 Git 差异。不得用基线接受本次新引入的失效链接或六件套。

设计与边界见
[`2026-07-30-documentation-checks.md`](../../.agent/designs/2026-07-30-documentation-checks.md)。
