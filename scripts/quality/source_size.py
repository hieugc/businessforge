#!/usr/bin/env python3
"""Bound the size of handwritten sources; count physical code lines, not comments."""
import argparse
import ast
import hashlib
import io
import json
import os
import re
import subprocess
import sys
import tokenize
from pathlib import Path, PurePosixPath

POLICY = "architecture/rules/source-size.json"
LIMIT, OVERLAP = 400, 420
C_STYLE = {".cs", ".js", ".jsx", ".ts", ".tsx", ".mjs", ".cjs", ".css", ".scss", ".sql"}
SOURCE = C_STYLE | {".py", ".sh", ".ps1", ".bash"}
IGNORED_DIRS = {".git", ".references", ".businessforge", ".venv", "bin", "obj", "dist",
                "generated-apps", "connected-projects", "node_modules", "__pycache__", "TestResults"}


def considered(path):
    return PurePosixPath(path).suffix.lower() in SOURCE or path in {".githooks/pre-commit", ".githooks/pre-push"}


def python_lines(text):
    # True docstrings are prose; an ordinary multiline string is still source.
    doc = set()
    for node in ast.walk(ast.parse(text)):
        if isinstance(node, (ast.Module, ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)):
            first = node.body[0] if node.body else None
            if isinstance(first, ast.Expr) and isinstance(first.value, ast.Constant) and isinstance(first.value.value, str):
                doc.add((first.lineno, first.col_offset, first.end_lineno))
    skip = {tokenize.COMMENT, tokenize.NL, tokenize.NEWLINE, tokenize.INDENT,
            tokenize.DEDENT, tokenize.ENCODING, tokenize.ENDMARKER}
    physical = text.splitlines()
    counted = set()
    for item in tokenize.generate_tokens(io.StringIO(text).readline):
        if item.type in skip:
            continue
        start, end = item.start[0], item.end[0]
        if item.type == tokenize.STRING and (start, item.start[1], end) in doc:
            continue
        counted.update(n for n in range(start, end + 1) if n <= len(physical) and physical[n - 1].strip())
    return len(counted)


def regex_end(line, start):
    """Recognize regex literals in expression positions before scanning comment markers."""
    previous = line[:start].rstrip()
    if previous and previous[-1] not in "=(:,[!&|?{;" and not re.search(r"\b(?:return|throw|case|yield)$", previous):
        return None
    in_group = False
    i = start + 1
    while i < len(line):
        char = line[i]
        if char == "\\":
            i += 2
            continue
        if char == "[":
            in_group = True
        elif char == "]":
            in_group = False
        elif char == "/" and not in_group:
            return i + 1
        i += 1
    return None


def c_lines(text, suffix):
    """Lex comments while retaining literals, including C# raw and TS template strings."""
    line_marker = "--" if suffix == ".sql" else None if suffix == ".css" else "//"
    block = 0
    delimiter = None
    verbatim = False
    count = 0
    for line in text.splitlines():
        i, code = 0, bool(delimiter and line.strip())
        while i < len(line):
            if block:
                if suffix in {".sql", ".scss"} and line.startswith("/*", i):
                    block += 1
                    i += 2
                elif line.startswith("*/", i):
                    block -= 1
                    i += 2
                else:
                    i += 1
                continue
            if delimiter:
                if line.startswith(delimiter, i):
                    i += len(delimiter)
                    if verbatim and line.startswith(delimiter, i):
                        i += len(delimiter)
                    else:
                        delimiter, verbatim = None, False
                elif line[i] == "\\" and not verbatim and len(delimiter) == 1:
                    i += 2
                else:
                    i += 1
                continue
            if line.startswith("/*", i):
                block = 1
                i += 2
            elif line_marker and line.startswith(line_marker, i):
                break
            elif line[i].isspace():
                i += 1
            else:
                code = True
                if suffix == ".cs" and line.startswith('"""', i):
                    match = re.match(r'"+', line[i:])
                    delimiter = match.group()
                    i += len(delimiter)
                elif suffix == ".sql" and (match := re.match(r"\$[A-Za-z_0-9]*\$", line[i:])):
                    delimiter = match.group()
                    i += len(delimiter)
                elif suffix in {".js", ".jsx", ".mjs", ".cjs", ".ts", ".tsx"} and line[i] == "/" and (
                    end := regex_end(line, i)
                ):
                    i = end
                elif line[i] in "\"'`":
                    delimiter = line[i]
                    verbatim = suffix == ".cs" and line[i] == '"' and (
                        (i > 0 and line[i-1] == "@") or (i > 1 and line[i-2:i] == "@$"))
                    i += 1
                else:
                    i += 1
        if code:
            count += 1
        # Ordinary C-family strings cannot span lines except via escaped newline;
        # C# raw/verbatim and JavaScript template literals remain open.
        if delimiter in {"'", '"'} and not verbatim and suffix != ".sql" and not line.endswith("\\"):
            delimiter = None
    return count


def shell_lines(text, powershell=False):
    """Count here-document bodies as source, even when a payload line starts with #."""
    terminators = []
    block = 0
    count = 0
    shell_here = re.compile(r"<<(?!<)(-?)\s*(['\"]?)([A-Za-z_][\w-]*)\2")
    for line in text.splitlines():
        stripped = line.strip()
        if terminators:
            if stripped:
                count += 1
            if line.lstrip("\t") == terminators[0]:
                terminators.pop(0)
            continue
        if powershell and (block or stripped.startswith("<#")):
            if not block:
                block = 1
                stripped = stripped[2:]
            end = stripped.find("#>")
            if end < 0:
                continue
            block = 0
            stripped = stripped[end + 2:].strip()
        if not stripped or stripped.startswith("#"):
            continue
        count += 1
        if powershell:
            if stripped.endswith("@'"):
                terminators.append("'@")
            elif stripped.endswith('@"'):
                terminators.append('"@')
        else:
            terminators.extend(match[3] for match in shell_here.finditer(line))
    return count


def count_lines(path, data):
    text = data.decode("utf-8-sig")
    suffix = PurePosixPath(path).suffix.lower()
    if suffix == ".py":
        return python_lines(text)
    if suffix in C_STYLE:
        return c_lines(text, suffix)
    return shell_lines(text, powershell=suffix == ".ps1")


def git(*args, **kwargs):
    return subprocess.check_output(["git", *args], **kwargs)


def staged_tree():
    if git("ls-files", "--unmerged", "-z"):
        raise ValueError("Cannot check source size with unresolved conflicts.")
    for record in filter(None, git("ls-files", "-s", "-z").split(b"\0")):
        metadata, path = record.split(b"\t", 1)
        mode, oid, stage = metadata.split()
        if stage == b"0" and mode in (b"100644", b"100755"):
            yield os.fsdecode(path), oid.decode()


def committed_tree(revision):
    commit = git("rev-parse", "--verify", "--end-of-options", revision + "^{commit}").strip().decode()
    for record in filter(None, git("ls-tree", "-r", "-z", commit).split(b"\0")):
        metadata, path = record.split(b"\t", 1)
        mode, kind, oid = metadata.split()
        if kind == b"blob" and mode in (b"100644", b"100755"):
            yield os.fsdecode(path), oid.decode()


def working_tree(root):
    try:
        top = git("rev-parse", "--show-toplevel", stderr=subprocess.DEVNULL).decode().rstrip("\n")
        if Path(top).resolve() == root:
            paths = set(filter(None, git("ls-files", "--cached", "--others", "--exclude-standard", "-z").split(b"\0")))
            return [os.fsdecode(path) for path in sorted(paths)]
    except subprocess.CalledProcessError:
        pass
    found = []
    for folder, directories, filenames in os.walk(root):
        directories[:] = [name for name in directories if name not in IGNORED_DIRS]
        found.extend((Path(folder) / name).relative_to(root).as_posix() for name in filenames)
    return sorted(found)


def validate(policy, sources):
    exceptions = policy["exceptions"]
    legacy = policy["legacy"]
    generated = set(policy["generated"])
    for entry in exceptions.values():
        if not LIMIT < entry["max"] <= OVERLAP or not entry["reason"].strip():
            raise ValueError(f"Exceptions must justify a maximum of {LIMIT + 1}–{OVERLAP} lines.")
    failures = []
    for path, data in sources.items():
        # These exact paths/roots are generator-owned; a header alone is not an exemption.
        if path in generated and b"<auto-generated" in data[:200]:
            continue
        lines = count_lines(path, data)
        limit = exceptions.get(path, {}).get("max", LIMIT)
        if lines <= limit:
            continue
        if legacy.get(path) == hashlib.sha256(data).hexdigest():
            continue
        failures.append(f"{path}: {lines} code lines exceed {limit}; split by responsibility.")
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--staged", action="store_true")
    mode.add_argument("--tree")
    mode.add_argument("--workspace", action="store_true")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    os.chdir(root)
    try:
        if args.workspace:
            files = [path for path in working_tree(root) if considered(path) or path == POLICY]
            sources = {path: Path(path).read_bytes() for path in files
                       if Path(path).is_file() and not Path(path).is_symlink()}
        else:
            tree = staged_tree() if args.staged else committed_tree(args.tree)
            sources = {path: git("cat-file", "blob", oid) for path, oid in tree
                       if considered(path) or path == POLICY}
        policy = json.loads(sources.pop(POLICY))
        failures = validate(policy, sources)
    except (OSError, ValueError, KeyError, SyntaxError, tokenize.TokenError, subprocess.SubprocessError) as error:
        print(f"Source size check unavailable: {type(error).__name__}", file=sys.stderr)
        return 2
    for failure in failures:
        print(failure, file=sys.stderr)
    if not failures:
        print(f"Source size check passed ({len(sources)} source files).")
    return int(bool(failures))


if __name__ == "__main__":
    sys.exit(main())
