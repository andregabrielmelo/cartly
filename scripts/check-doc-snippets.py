#!/usr/bin/env python3
"""Checks that the docs' code snippets and paths still match the repository.

Run from anywhere: python3 scripts/check-doc-snippets.py [markdown files or folders]
(default: docs/content/stack and .claude/rules). It checks, in each Markdown file:

- snippets: a fenced code block whose previous non-empty line is a backticked source path
  followed by a colon (`backend/src/.../File.cs`:) must still be in that file. Every line of the
  snippet, trimmed, must appear in the file in the same order; blank lines and elisions
  (a line that is only `// ...` or `...`) are skipped, so a snippet may leave lines out.
- paths: every backticked path that starts with backend/, frontend/, docs/ or scripts/ exists.
- relrefs: every {{< relref "page#anchor" >}} names a page under docs/content (the anchor
  itself isn't checked; a Hugo build does that).

Exits 1 with a list of failures, 0 when everything matches.
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CONTENT = ROOT / "docs" / "content"
SOURCE_LINE = re.compile(r"^`([\w./-]+\.\w+)`:\s*$")
FENCE = re.compile(r"^```(\w*)\s*$")
PATH = re.compile(r"`((?:backend|frontend|docs|scripts)/[\w./-]+)`")
RELREF = re.compile(r'relref "([^"#]+)(?:#[^"]*)?"')
ELISIONS = {"// ...", "...", "# ..."}


def code_blocks(lines):
    """Yields (source path or None, first line number, the block's lines)."""
    i = 0
    while i < len(lines):
        opening = FENCE.match(lines[i])
        if opening is None:
            i += 1
            continue
        previous = next((line for line in reversed(lines[:i]) if line.strip()), "")
        source = SOURCE_LINE.match(previous.strip())
        start = i + 1
        i += 1
        while i < len(lines) and not lines[i].startswith("```"):
            i += 1
        yield (source.group(1) if source else None), start, lines[start:i]
        i += 1


def check_snippet(path, block):
    """The snippet's first line that isn't in the file in order, or None."""
    source = [line.strip() for line in (ROOT / path).read_text(encoding="utf-8").splitlines()]
    position = 0
    for line in block:
        wanted = line.strip()
        if not wanted or wanted in ELISIONS:
            continue
        try:
            position = source.index(wanted, position) + 1
        except ValueError:
            return wanted
    return None


def check_file(markdown):
    failures = []
    text = markdown.read_text(encoding="utf-8")
    lines = text.splitlines()
    shown = markdown.relative_to(ROOT) if markdown.is_relative_to(ROOT) else markdown

    for source, start, block in code_blocks(lines):
        if source is None:
            continue
        if not (ROOT / source).is_file():
            failures.append(f"{shown}:{start}: snippet source {source} doesn't exist")
            continue
        missing = check_snippet(source, block)
        if missing is not None:
            failures.append(f"{shown}:{start}: not in {source} (in this order): {missing}")

    for number, line in enumerate(lines, start=1):
        for path in PATH.findall(line):
            if not (ROOT / path.rstrip("/.")).exists():
                failures.append(f"{shown}:{number}: path {path} doesn't exist")
        for page in RELREF.findall(line):
            page = page.strip("/")
            candidates = [CONTENT / f"{page}.md", CONTENT / page / "_index.md"]
            # A relref inside the architecture-decisions folder may name a sibling ADR.
            candidates.append(markdown.parent / f"{page}.md")
            if not any(candidate.is_file() for candidate in candidates):
                failures.append(f"{shown}:{number}: relref {page} names no page")
    return failures


def main(arguments):
    targets = [Path(argument) for argument in arguments] or [CONTENT / "stack", ROOT / ".claude" / "rules"]
    files = []
    for target in targets:
        target = target if target.is_absolute() else Path.cwd() / target
        files.extend(sorted(target.rglob("*.md")) if target.is_dir() else [target])

    failures = [failure for markdown in files for failure in check_file(markdown.resolve())]
    for failure in failures:
        print(failure)
    print(f"Checked {len(files)} files: {len(failures)} failures.")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
