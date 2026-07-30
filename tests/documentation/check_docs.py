#!/usr/bin/env python3
"""Repository documentation governance checks."""

from __future__ import annotations

import argparse
import json
import posixpath
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path, PurePosixPath
from typing import Dict, Iterable, Iterator, List, Optional, Sequence, Set, Tuple
from urllib.parse import unquote


LEGACY_SUITE_FILES = (
    "01-FEATURE.md",
    "02-SPEC.md",
    "03-DESIGN.md",
    "04-TASKS.md",
    "05-TESTS.md",
    "06-CONVENTIONS.md",
)
LEGACY_BITS = {name: 1 << index for index, name in enumerate(LEGACY_SUITE_FILES)}
ALLOWED_PENDING_STATUS = "待决定"

INLINE_LINK_RE = re.compile(
    r"!?\[[^\]]*\]\(\s*(?P<target><[^>]+>|[^\s)]+)"
)
REFERENCE_LINK_RE = re.compile(
    r"^\s{0,3}\[[^\]]+\]:\s*(?P<target><[^>]+>|\S+)"
)
URI_SCHEME_RE = re.compile(r"^[A-Za-z][A-Za-z0-9+.-]*:")
ADR_FILE_RE = re.compile(r"^(?P<number>\d{4})-[^/]+\.md$", re.IGNORECASE)
PENDING_HEADING_RE = re.compile(r"^##\s+(?P<id>PD-\d{3})\b", re.MULTILINE)
PENDING_STATUS_RE = re.compile(
    r"^\s*-\s*\*\*状态\*\*[：:]\s*(?P<status>.+?)\s*$",
    re.MULTILINE,
)


@dataclass(frozen=True, order=True)
class Violation:
    code: str
    path: str
    message: str


@dataclass(frozen=True)
class LinkOccurrence:
    source: str
    target: str
    line: int
    resolved: str

    @property
    def key(self) -> Tuple[str, str]:
        return self.source, self.target


@dataclass
class Snapshot:
    root: Path
    files: Set[str]
    directories: Set[str]

    @classmethod
    def create(cls, root: Path, paths: Iterable[str]) -> "Snapshot":
        normalized_files: Set[str] = set()
        directories: Set[str] = set()
        for raw_path in paths:
            normalized = normalize_repo_path(raw_path)
            if not normalized:
                continue
            absolute = root / PurePosixPath(normalized)
            if not absolute.is_file():
                continue
            normalized_files.add(normalized)
            parent = PurePosixPath(normalized).parent
            while str(parent) not in ("", "."):
                directories.add(parent.as_posix())
                parent = parent.parent
        return cls(root=root, files=normalized_files, directories=directories)

    @property
    def markdown_files(self) -> List[str]:
        return sorted(path for path in self.files if path.lower().endswith(".md"))


def normalize_repo_path(path: str) -> str:
    normalized = path.replace("\\", "/")
    normalized = posixpath.normpath(normalized)
    if normalized == ".":
        return ""
    return normalized[2:] if normalized.startswith("./") else normalized


def discover_repository_paths(root: Path) -> List[str]:
    command = [
        "git",
        "-C",
        str(root),
        "ls-files",
        "-z",
        "--cached",
        "--others",
        "--exclude-standard",
    ]
    try:
        result = subprocess.run(
            command,
            check=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
    except (OSError, subprocess.CalledProcessError) as error:
        raise RuntimeError(f"Unable to enumerate repository files: {error}") from error
    return [
        item.decode("utf-8", errors="surrogateescape")
        for item in result.stdout.split(b"\0")
        if item
    ]


def strip_inline_code(line: str) -> str:
    output: List[str] = []
    index = 0
    while index < len(line):
        if line[index] != "`":
            output.append(line[index])
            index += 1
            continue
        run_end = index
        while run_end < len(line) and line[run_end] == "`":
            run_end += 1
        marker = line[index:run_end]
        close = line.find(marker, run_end)
        if close == -1:
            output.append(line[index])
            index += 1
            continue
        output.extend(" " * (close + len(marker) - index))
        index = close + len(marker)
    return "".join(output)


def iter_markdown_targets(text: str) -> Iterator[Tuple[int, str]]:
    fence_marker: Optional[str] = None
    for line_number, line in enumerate(text.splitlines(), start=1):
        fence_match = re.match(r"^\s*(`{3,}|~{3,})", line)
        if fence_match:
            marker = fence_match.group(1)
            if fence_marker is None:
                fence_marker = marker[0]
            elif marker[0] == fence_marker:
                fence_marker = None
            continue
        if fence_marker is not None:
            continue

        visible = strip_inline_code(line)
        for match in INLINE_LINK_RE.finditer(visible):
            yield line_number, match.group("target")
        reference_match = REFERENCE_LINK_RE.match(visible)
        if reference_match:
            yield line_number, reference_match.group("target")


def is_ignored_target(target: str) -> bool:
    return (
        not target
        or target.startswith("#")
        or target.startswith("/")
        or target.startswith("//")
        or URI_SCHEME_RE.match(target) is not None
    )


def resolve_relative_target(source: str, target: str) -> Optional[str]:
    cleaned = target.strip()
    if cleaned.startswith("<") and cleaned.endswith(">"):
        cleaned = cleaned[1:-1].strip()
    if is_ignored_target(cleaned):
        return None
    path_part = cleaned.split("#", 1)[0].split("?", 1)[0]
    if not path_part:
        return None
    path_part = unquote(path_part).replace("\\", "/")
    source_directory = posixpath.dirname(source)
    resolved = posixpath.normpath(posixpath.join(source_directory, path_part))
    return resolved


def scan_broken_links(snapshot: Snapshot) -> Dict[Tuple[str, str], LinkOccurrence]:
    broken: Dict[Tuple[str, str], LinkOccurrence] = {}
    for source in snapshot.markdown_files:
        text = (snapshot.root / PurePosixPath(source)).read_text(
            encoding="utf-8",
            errors="replace",
        )
        for line, raw_target in iter_markdown_targets(text):
            target = raw_target.strip().strip("<>")
            resolved = resolve_relative_target(source, raw_target)
            if resolved is None:
                continue
            if (
                resolved.startswith("../")
                or resolved not in snapshot.files
                and resolved not in snapshot.directories
            ):
                occurrence = LinkOccurrence(source, target, line, resolved)
                broken.setdefault(occurrence.key, occurrence)
    return broken


def collect_legacy_masks(snapshot: Snapshot) -> Dict[str, int]:
    masks: Dict[str, int] = {}
    for path in snapshot.files:
        name = PurePosixPath(path).name
        bit = LEGACY_BITS.get(name)
        if bit is None:
            continue
        directory = PurePosixPath(path).parent.as_posix()
        masks[directory] = masks.get(directory, 0) | bit
    return dict(sorted(masks.items()))


def extract_markdown_table_paths(
    text: str,
    start_heading: str,
    end_heading: str,
) -> List[str]:
    start = text.find(start_heading)
    end = text.find(end_heading, start + len(start_heading))
    if start == -1 or end == -1:
        return []
    paths: List[str] = []
    for line in text[start:end].splitlines():
        if not line.startswith("|"):
            continue
        columns = [column.strip() for column in line.strip("|").split("|")]
        if len(columns) < 2 or columns[0] in ("子项目", "--------"):
            continue
        if set(columns[0]) <= {"-", ":"}:
            continue
        match = re.search(r"`([^`]+)`", columns[1])
        if match:
            paths.append(normalize_repo_path(match.group(1)))
    return paths


def check_project_structure(snapshot: Snapshot) -> List[Violation]:
    project_path = "PROJECT.md"
    if project_path not in snapshot.files:
        return [Violation("PROJECT_MISSING", project_path, "PROJECT.md is required.")]

    text = (snapshot.root / project_path).read_text(encoding="utf-8")
    overview = re.search(
        r"包含\s*(?P<services>\d+)\s*个后端微服务.*?"
        r"(?P<bffs>\d+)\s*个\s*BFF",
        text,
        re.DOTALL,
    )
    if overview is None:
        return [
            Violation(
                "PROJECT_COUNTS_MISSING",
                project_path,
                "Repository overview must state microservice and BFF counts.",
            )
        ]

    service_paths = extract_markdown_table_paths(
        text,
        "### 核心微服务 (services/)",
        "### BFF 门户服务",
    )
    bff_paths = extract_markdown_table_paths(
        text,
        "### BFF 门户服务",
        "### 共享库",
    )
    violations: List[Violation] = []
    declared_services = int(overview.group("services"))
    declared_bffs = int(overview.group("bffs"))
    if declared_services != len(service_paths):
        violations.append(
            Violation(
                "PROJECT_SERVICE_COUNT",
                project_path,
                f"Declared {declared_services} microservices but table has "
                f"{len(service_paths)} rows.",
            )
        )
    if declared_bffs != len(bff_paths):
        violations.append(
            Violation(
                "PROJECT_BFF_COUNT",
                project_path,
                f"Declared {declared_bffs} BFFs but table has {len(bff_paths)} rows.",
            )
        )

    formal_projects = service_paths + bff_paths + ["src/ruoyu.common"]
    for project in formal_projects:
        if project not in snapshot.directories:
            violations.append(
                Violation(
                    "PROJECT_PATH_MISSING",
                    project_path,
                    f"Project path does not exist: {project}",
                )
            )
            continue
        docs_entry = f"{project}/docs/README.md"
        if docs_entry not in snapshot.files:
            violations.append(
                Violation(
                    "PROJECT_DOCS_ENTRY_MISSING",
                    docs_entry,
                    f"Formal project is missing its documentation entry: {project}",
                )
            )
    return violations


def check_context_map(
    snapshot: Snapshot,
    broken_links: Dict[Tuple[str, str], LinkOccurrence],
) -> List[Violation]:
    path = "CONTEXT-MAP.md"
    if path not in snapshot.files:
        return [Violation("CONTEXT_MAP_MISSING", path, "CONTEXT-MAP.md is required.")]
    return [
        Violation(
            "CONTEXT_LINK_BROKEN",
            occurrence.source,
            f"Line {occurrence.line}: {occurrence.target} resolves to "
            f"{occurrence.resolved}, which does not exist.",
        )
        for occurrence in broken_links.values()
        if occurrence.source == path
    ]


def check_adr_numbers(snapshot: Snapshot) -> List[Violation]:
    numbers: Dict[Tuple[str, str], List[str]] = {}
    for path in snapshot.markdown_files:
        pure_path = PurePosixPath(path)
        if not any(part.casefold() == "adr" for part in pure_path.parts[:-1]):
            continue
        match = ADR_FILE_RE.match(pure_path.name)
        if match is None:
            continue
        key = (pure_path.parent.as_posix(), match.group("number"))
        numbers.setdefault(key, []).append(path)

    violations: List[Violation] = []
    for (directory, number), paths in sorted(numbers.items()):
        if len(paths) > 1:
            violations.append(
                Violation(
                    "ADR_NUMBER_DUPLICATE",
                    directory,
                    f"ADR number {number} is used by: {', '.join(sorted(paths))}",
                )
            )
    return violations


def check_pending_decisions(snapshot: Snapshot) -> List[Violation]:
    violations: List[Violation] = []
    for path in sorted(snapshot.files):
        if PurePosixPath(path).name.casefold() == "humanreview.md":
            violations.append(
                Violation(
                    "HUMAN_REVIEW_FORBIDDEN",
                    path,
                    "Use docs/pending-decisions.md for genuine unresolved decisions.",
                )
            )

    pending_path = "docs/pending-decisions.md"
    if pending_path not in snapshot.files:
        return violations
    text = (snapshot.root / pending_path).read_text(encoding="utf-8")
    headings = list(PENDING_HEADING_RE.finditer(text))
    if not headings:
        violations.append(
            Violation(
                "PENDING_EMPTY",
                pending_path,
                "Delete the pending decision file when it has no PD-NNN items.",
            )
        )
        return violations

    for index, heading in enumerate(headings):
        section_end = headings[index + 1].start() if index + 1 < len(headings) else len(text)
        section = text[heading.end():section_end]
        decision_id = heading.group("id")
        status_match = PENDING_STATUS_RE.search(section)
        if status_match is None:
            violations.append(
                Violation(
                    "PENDING_STATUS_MISSING",
                    pending_path,
                    f"{decision_id} must declare **状态**.",
                )
            )
            continue
        status = status_match.group("status").strip()
        if status != ALLOWED_PENDING_STATUS:
            violations.append(
                Violation(
                    "PENDING_STATUS_RESOLVED",
                    pending_path,
                    f"{decision_id} has status '{status}'; resolved items must move "
                    "to their authority document or issue.",
                )
            )
    return violations


def parse_broken_link_baseline(data: Dict[str, object]) -> Set[Tuple[str, str]]:
    raw_entries = data.get("broken_links", [])
    if not isinstance(raw_entries, list):
        raise ValueError("baseline broken_links must be a list")
    result: Set[Tuple[str, str]] = set()
    for entry in raw_entries:
        if (
            not isinstance(entry, list)
            or len(entry) != 2
            or not all(isinstance(value, str) for value in entry)
        ):
            raise ValueError("each broken_links entry must be [source, target]")
        result.add((normalize_repo_path(entry[0]), entry[1]))
    return result


def parse_legacy_baseline(data: Dict[str, object]) -> Dict[str, int]:
    raw_masks = data.get("legacy_suite_masks", {})
    if not isinstance(raw_masks, dict):
        raise ValueError("baseline legacy_suite_masks must be an object")
    result: Dict[str, int] = {}
    for path, mask in raw_masks.items():
        if not isinstance(path, str) or not isinstance(mask, int) or not 0 < mask < 64:
            raise ValueError("legacy suite masks must map paths to integers from 1 to 63")
        result[normalize_repo_path(path)] = mask
    return result


def check_baselines(
    broken_links: Dict[Tuple[str, str], LinkOccurrence],
    legacy_masks: Dict[str, int],
    baseline: Dict[str, object],
) -> List[Violation]:
    expected_links = parse_broken_link_baseline(baseline)
    actual_links = set(broken_links)
    expected_legacy = parse_legacy_baseline(baseline)
    violations: List[Violation] = []

    for key in sorted(actual_links - expected_links):
        occurrence = broken_links[key]
        violations.append(
            Violation(
                "LINK_BROKEN_NEW",
                occurrence.source,
                f"Line {occurrence.line}: {occurrence.target} resolves to "
                f"{occurrence.resolved}, which does not exist.",
            )
        )
    for source, target in sorted(expected_links - actual_links):
        violations.append(
            Violation(
                "BASELINE_LINK_STALE",
                source,
                f"Remove repaired or deleted link from baseline: {target}",
            )
        )

    all_legacy_directories = sorted(set(legacy_masks) | set(expected_legacy))
    for directory in all_legacy_directories:
        actual = legacy_masks.get(directory)
        expected = expected_legacy.get(directory)
        if expected is None:
            violations.append(
                Violation(
                    "LEGACY_SUITE_NEW",
                    directory,
                    "New legacy six-file-suite directory is forbidden.",
                )
            )
        elif actual is None:
            violations.append(
                Violation(
                    "BASELINE_LEGACY_STALE",
                    directory,
                    "Remove migrated legacy directory from baseline.",
                )
            )
        elif actual != expected:
            added = actual & ~expected
            removed = expected & ~actual
            if added:
                violations.append(
                    Violation(
                        "LEGACY_SUITE_FILES_ADDED",
                        directory,
                        f"Legacy suite mask added bits: {added}.",
                    )
                )
            if removed:
                violations.append(
                    Violation(
                        "BASELINE_LEGACY_STALE",
                        directory,
                        f"Legacy suite mask removed bits: {removed}; tighten baseline.",
                    )
                )
    return violations


def run_checks(
    root: Path,
    baseline: Dict[str, object],
    paths: Optional[Sequence[str]] = None,
) -> Tuple[List[Violation], Snapshot, int, int]:
    snapshot = Snapshot.create(
        root,
        paths if paths is not None else discover_repository_paths(root),
    )
    broken_links = scan_broken_links(snapshot)
    legacy_masks = collect_legacy_masks(snapshot)
    violations = check_baselines(broken_links, legacy_masks, baseline)
    violations.extend(check_project_structure(snapshot))
    violations.extend(check_context_map(snapshot, broken_links))
    violations.extend(check_adr_numbers(snapshot))
    violations.extend(check_pending_decisions(snapshot))
    return (
        sorted(set(violations)),
        snapshot,
        len(broken_links),
        len(legacy_masks),
    )


def build_baseline(snapshot: Snapshot) -> Dict[str, object]:
    broken_links = scan_broken_links(snapshot)
    return {
        "version": 1,
        "broken_links": [
            [source, target]
            for source, target in sorted(broken_links)
        ],
        "legacy_suite_masks": collect_legacy_masks(snapshot),
    }


def write_baseline(path: Path, data: Dict[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + ".tmp")
    with temporary.open("w", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    temporary.replace(path)


def find_repository_root(start: Path) -> Path:
    current = start.resolve()
    for candidate in (current, *current.parents):
        if (candidate / "PROJECT.md").is_file() and (candidate / ".git").exists():
            return candidate
    raise RuntimeError("Unable to find repository root containing PROJECT.md and .git")


def load_baseline(path: Path) -> Dict[str, object]:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError as error:
        raise ValueError(f"Baseline file does not exist: {path}") from error
    except json.JSONDecodeError as error:
        raise ValueError(f"Invalid baseline JSON: {error}") from error
    if not isinstance(data, dict) or data.get("version") != 1:
        raise ValueError("Baseline must be an object with version 1")
    parse_broken_link_baseline(data)
    parse_legacy_baseline(data)
    return data


def parse_args(argv: Sequence[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--root",
        type=Path,
        help="Repository root. Defaults to discovery from the current directory.",
    )
    parser.add_argument(
        "--baseline",
        type=Path,
        help="Baseline path. Defaults to tests/documentation/baseline.json.",
    )
    parser.add_argument(
        "--refresh-baseline",
        action="store_true",
        help="Rewrite the baseline from the current repository after review.",
    )
    return parser.parse_args(argv)


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = parse_args(argv if argv is not None else sys.argv[1:])
    try:
        root = args.root.resolve() if args.root else find_repository_root(Path.cwd())
        baseline_path = (
            args.baseline.resolve()
            if args.baseline
            else root / "tests/documentation/baseline.json"
        )
        paths = discover_repository_paths(root)
        snapshot = Snapshot.create(root, paths)
        if args.refresh_baseline:
            write_baseline(baseline_path, build_baseline(snapshot))
            print(f"Baseline refreshed: {baseline_path.relative_to(root)}")
            return 0

        baseline = load_baseline(baseline_path)
        violations, snapshot, broken_count, legacy_count = run_checks(
            root,
            baseline,
            paths,
        )
    except (RuntimeError, ValueError, OSError) as error:
        print(f"ERROR [CONFIG] {error}", file=sys.stderr)
        return 2

    if violations:
        for violation in violations:
            print(
                f"ERROR [{violation.code}] {violation.path}: {violation.message}",
                file=sys.stderr,
            )
        print(
            f"Documentation checks failed with {len(violations)} violation(s).",
            file=sys.stderr,
        )
        return 1

    print(
        "Documentation checks passed: "
        f"{len(snapshot.markdown_files)} Markdown files, "
        f"{broken_count} baselined broken links, "
        f"{legacy_count} legacy suite directories."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
