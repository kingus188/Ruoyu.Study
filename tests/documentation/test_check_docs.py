#!/usr/bin/env python3
"""Tests for documentation governance checks."""

from __future__ import annotations

import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))

import check_docs  # noqa: E402


class DocumentationCheckTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary_directory = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary_directory.name)

    def tearDown(self) -> None:
        self.temporary_directory.cleanup()

    def write(self, relative_path: str, content: str = "") -> None:
        path = self.root / relative_path
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")

    def snapshot(self) -> check_docs.Snapshot:
        paths = [
            path.relative_to(self.root).as_posix()
            for path in self.root.rglob("*")
            if path.is_file()
        ]
        return check_docs.Snapshot.create(self.root, paths)

    def minimal_project(self) -> None:
        self.write(
            "PROJECT.md",
            """# Project

## 仓库概览
包含 1 个后端微服务、1 个共享类库、1 个 BFF 门户服务。

### 核心微服务 (services/)
| 子项目 | 目录 |
|---|---|
| Service | `src/services/service` |

### BFF 门户服务
| 子项目 | 目录 |
|---|---|
| Portal | `src/portal` |

### 共享库
""",
        )
        self.write("src/services/service/app.txt", "service")
        self.write("src/services/service/docs/README.md", "# Service")
        self.write("src/portal/app.txt", "portal")
        self.write("src/portal/docs/README.md", "# Portal")
        self.write("src/ruoyu.common/app.txt", "common")
        self.write("src/ruoyu.common/docs/README.md", "# Common")
        self.write("CONTEXT-MAP.md", "[Context](./src/services/service/CONTEXT.md)")
        self.write("src/services/service/CONTEXT.md", "# Context")

    def test_link_scanner_ignores_external_inline_code_and_fences(self) -> None:
        self.write("docs/target.md", "# Target")
        self.write(
            "docs/source.md",
            """[valid](./target.md)
[external](https://example.com/missing)
`[inline](./missing-inline.md)`
```markdown
[fenced](./missing-fenced.md)
```
""",
        )
        broken = check_docs.scan_broken_links(self.snapshot())
        self.assertEqual({}, broken)

    def test_link_baseline_detects_new_and_stale_entries(self) -> None:
        self.write("docs/source.md", "[broken](./missing.md)")
        snapshot = self.snapshot()
        broken = check_docs.scan_broken_links(snapshot)
        baseline = {"broken_links": [], "legacy_suite_masks": {}}
        codes = {
            item.code
            for item in check_docs.check_baselines(broken, {}, baseline)
        }
        self.assertIn("LINK_BROKEN_NEW", codes)

        matching = {
            "broken_links": [["docs/source.md", "./missing.md"]],
            "legacy_suite_masks": {},
        }
        self.assertEqual([], check_docs.check_baselines(broken, {}, matching))

        self.write("docs/missing.md", "# Fixed")
        repaired = check_docs.scan_broken_links(self.snapshot())
        codes = {
            item.code
            for item in check_docs.check_baselines(repaired, {}, matching)
        }
        self.assertIn("BASELINE_LINK_STALE", codes)

    def test_legacy_suite_baseline_detects_additions_and_removals(self) -> None:
        directory = "docs/modules/Capability"
        self.write(f"{directory}/01-FEATURE.md", "# Feature")
        masks = check_docs.collect_legacy_masks(self.snapshot())
        matching = {
            "broken_links": [],
            "legacy_suite_masks": {directory: 1},
        }
        self.assertEqual([], check_docs.check_baselines({}, masks, matching))

        self.write(f"{directory}/02-SPEC.md", "# Spec")
        added_masks = check_docs.collect_legacy_masks(self.snapshot())
        codes = {
            item.code
            for item in check_docs.check_baselines({}, added_masks, matching)
        }
        self.assertIn("LEGACY_SUITE_FILES_ADDED", codes)

        (self.root / directory / "01-FEATURE.md").unlink()
        (self.root / directory / "02-SPEC.md").unlink()
        removed_masks = check_docs.collect_legacy_masks(self.snapshot())
        codes = {
            item.code
            for item in check_docs.check_baselines({}, removed_masks, matching)
        }
        self.assertIn("BASELINE_LEGACY_STALE", codes)

    def test_project_counts_paths_and_document_entries(self) -> None:
        self.minimal_project()
        snapshot = self.snapshot()
        self.assertEqual([], check_docs.check_project_structure(snapshot))

        (self.root / "src/portal/docs/README.md").unlink()
        violations = check_docs.check_project_structure(self.snapshot())
        self.assertIn(
            "PROJECT_DOCS_ENTRY_MISSING",
            {item.code for item in violations},
        )

        project = (self.root / "PROJECT.md").read_text(encoding="utf-8")
        self.write("PROJECT.md", project.replace("包含 1 个后端", "包含 2 个后端"))
        violations = check_docs.check_project_structure(self.snapshot())
        self.assertIn("PROJECT_SERVICE_COUNT", {item.code for item in violations})

    def test_context_map_broken_link_is_not_covered_by_general_baseline(self) -> None:
        self.write("CONTEXT-MAP.md", "[Missing](./missing-context.md)")
        snapshot = self.snapshot()
        broken = check_docs.scan_broken_links(snapshot)
        violations = check_docs.check_context_map(snapshot, broken)
        self.assertEqual(["CONTEXT_LINK_BROKEN"], [item.code for item in violations])

    def test_duplicate_adr_numbers_fail_within_same_directory(self) -> None:
        self.write("docs/adr/0001-first.md", "# First")
        self.write("docs/adr/0001-second.md", "# Second")
        violations = check_docs.check_adr_numbers(self.snapshot())
        self.assertEqual(["ADR_NUMBER_DUPLICATE"], [item.code for item in violations])

    def test_pending_decisions_and_human_review_rules(self) -> None:
        self.write(
            "docs/pending-decisions.md",
            """# Pending

## PD-001 Decision

- **状态**：已完成
""",
        )
        self.write("src/service/docs/HumanReview.md", "# Review")
        codes = {
            item.code
            for item in check_docs.check_pending_decisions(self.snapshot())
        }
        self.assertIn("PENDING_STATUS_RESOLVED", codes)
        self.assertIn("HUMAN_REVIEW_FORBIDDEN", codes)

        self.write(
            "docs/pending-decisions.md",
            """# Pending

## PD-001 Decision

- **状态**：待决定
""",
        )
        (self.root / "src/service/docs/HumanReview.md").unlink()
        self.assertEqual(
            [],
            check_docs.check_pending_decisions(self.snapshot()),
        )

    def test_cli_returns_failure_for_new_broken_link_and_success_after_fix(self) -> None:
        self.minimal_project()
        self.write("docs/source.md", "[Broken](./target.md)")
        baseline_path = self.root / "baseline.json"
        baseline_path.write_text(
            json.dumps(
                {
                    "version": 1,
                    "broken_links": [],
                    "legacy_suite_masks": {},
                }
            ),
            encoding="utf-8",
        )

        paths = sorted(self.snapshot().files)
        output = io.StringIO()
        with mock.patch.object(
            check_docs,
            "discover_repository_paths",
            return_value=paths,
        ), contextlib.redirect_stdout(output), contextlib.redirect_stderr(output):
            exit_code = check_docs.main(
                ["--root", str(self.root), "--baseline", str(baseline_path)]
            )
        self.assertEqual(1, exit_code)
        self.assertIn("LINK_BROKEN_NEW", output.getvalue())

        self.write("docs/target.md", "# Target")
        paths = sorted(self.snapshot().files)
        output = io.StringIO()
        with mock.patch.object(
            check_docs,
            "discover_repository_paths",
            return_value=paths,
        ), contextlib.redirect_stdout(output), contextlib.redirect_stderr(output):
            exit_code = check_docs.main(
                ["--root", str(self.root), "--baseline", str(baseline_path)]
            )
        self.assertEqual(0, exit_code)
        self.assertIn("Documentation checks passed", output.getvalue())


if __name__ == "__main__":
    unittest.main()
