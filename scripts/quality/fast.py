#!/usr/bin/env python3
"""Fast syntax checks against the Git index or one committed tree, not editor buffers."""
import argparse
import json
import os
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import PurePosixPath


def git(*args):
    return subprocess.check_output(["git", *args])


def entries(args):
    if args.staged:
        diff = subprocess.run(["git", "diff", "--cached", "--check"], check=False,
                              stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        if diff.returncode:
            raise ValueError("staged whitespace errors; inspect with git diff --cached --check")
        if git("ls-files", "--unmerged", "-z"):
            raise ValueError("the index contains unresolved conflicts")
        changed = set(git("diff", "--cached", "--name-only", "--diff-filter=ACMRT", "-z").split(b"\0"))
        for record in filter(None, git("ls-files", "-s", "-z").split(b"\0")):
            meta, path = record.split(b"\t", 1)
            mode, oid, stage = meta.split()
            if stage == b"0" and path in changed and mode in (b"100644", b"100755"):
                yield os.fsdecode(path), oid.decode()
    else:
        obj = git("rev-parse", "--verify", "--end-of-options", args.tree + "^{commit}").strip().decode()
        for record in filter(None, git("ls-tree", "-r", "-z", obj).split(b"\0")):
            meta, path = record.split(b"\t", 1)
            mode, kind, oid = meta.split()
            if kind == b"blob" and mode in (b"100644", b"100755"):
                yield os.fsdecode(path), oid.decode()


def check(path, oid, suffix):
    data = git("cat-file", "blob", oid)
    if suffix == ".json":
        json.loads(data)
    elif suffix == ".py":
        compile(data, path, "exec", dont_inherit=True)
    elif suffix in (".xml", ".csproj", ".slnx", ".proj", ".props", ".targets"):
        ET.fromstring(data)
    else:
        command = ["bash", "-n"] if suffix == ".sh" or path.startswith(".githooks/") else [
            "ruby", "-rpsych", "-e", "Psych.parse_stream(STDIN.read)"
        ]
        result = subprocess.run(command, input=data, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL, timeout=15)
        if result.returncode:
            raise ValueError("shell syntax error" if command[0] == "bash" else "YAML syntax error")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--staged", action="store_true")
    mode.add_argument("--tree", metavar="COMMIT")
    args = parser.parse_args()
    supported = {".json", ".py", ".xml", ".csproj", ".slnx", ".proj", ".props", ".targets", ".sh", ".yml", ".yaml"}
    count = failed = 0
    try:
        for path, oid in entries(args):
            suffix = PurePosixPath(path).suffix.lower()
            if suffix not in supported and not path.startswith(".githooks/"):
                continue
            count += 1
            try:
                check(path, oid, suffix)
            except SyntaxError as error:
                print(f"{path}: syntax error on line {error.lineno}", file=sys.stderr)
                failed += 1
            except (ValueError, ET.ParseError, OSError, subprocess.SubprocessError) as error:
                # Never print input lines or Git blob contents in CI/hook diagnostics.
                print(f"{path}: invalid {suffix.lstrip('.') or 'hook'} syntax or checker unavailable ({type(error).__name__})",
                      file=sys.stderr)
                failed += 1
    except (ValueError, OSError, subprocess.SubprocessError) as error:
        print(f"Fast checks unavailable: {error}", file=sys.stderr)
        return 2
    print(f"Fast checks: {count - failed}/{count} passed ({'index' if args.staged else args.tree}).")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
