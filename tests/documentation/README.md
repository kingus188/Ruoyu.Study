# Documentation Governance Checks

This directory holds the repository-level documentation governance checks, their tests and the historical baseline.

## Usage

```bash
# 运行仓库检查
python3 tests/documentation/check_docs.py

# 运行 checker 单元测试
python3 tests/documentation/test_check_docs.py

# 仅运行提交前文档检查
./tests/integration/scripts/pre-commit.sh --docs-only
```

The checks cover:

- Markdown relative file, directory and image targets;
- `PROJECT.md` microservice/BFF counts, project paths and documentation entries;
- `CONTEXT-MAP.md` references;
- duplicate ADR numbers;
- the lifecycle of `docs/pending-decisions.md` and `HumanReview.md`;
- new or restored historical six-file suites.

## Historical Baseline

[`baseline.json`](./baseline.json) allows only the currently known broken links and historical six-file suites. The actual scan result must match the baseline exactly, so the baseline must also be tightened whenever a historical problem is fixed or a six-file suite is migrated.

```bash
python3 tests/documentation/check_docs.py --refresh-baseline
```

Review the failures and the Git diff before refreshing the baseline. Do not use the baseline to accept broken links or six-file suites introduced by the current change.

For design and boundaries, see
[`2026-07-30-documentation-checks.md`](../../.agent/designs/2026-07-30-documentation-checks.md).
