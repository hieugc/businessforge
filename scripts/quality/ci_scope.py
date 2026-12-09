#!/usr/bin/env python3
"""Select related CI tests without narrowing main or unknown/shared changes."""
import argparse
import os
from pathlib import PurePosixPath
import re
import subprocess


STUDIO = "src/BusinessForge.Studio/"
MODEL_PREFIXES = (
    STUDIO + "src/features/business-definition/",
    STUDIO + "src/features/entity-designer/",
    STUDIO + "src/features/review/",
)
MODEL_FILES = {
    STUDIO + "tests/model-draft.test.mjs",
    STUDIO + "tests/permission-diff.test.mjs",
}
GENERATION_PREFIX = STUDIO + "src/features/generation/"
GENERATION_FILES = {STUDIO + "tests/generation-api.test.mjs"}
LOCAL_SOURCE_SUFFIXES = {".ts", ".tsx", ".css"}
SHA = re.compile(r"[a-f0-9]{40}")


def feature_group(path):
    if path in MODEL_FILES:
        return "studio-model"
    if path in GENERATION_FILES:
        return "studio-generation"
    candidate = PurePosixPath(path)
    # Generated output has a wider producer/consumer graph than an ordinary UI file.
    if (candidate.suffix not in LOCAL_SOURCE_SUFFIXES or "generated" in candidate.parts
            or ".generated." in candidate.name or ".." in candidate.parts):
        return None
    if path.startswith(MODEL_PREFIXES):
        return "studio-model"
    if path.startswith(GENERATION_PREFIX):
        return "studio-generation"
    return None


def classify(paths):
    features = set()
    for path in paths:
        tag = feature_group(path)
        if tag is None:
            return "full", (), "shared or unclassified change"
        features.add(tag)
    if not features:
        return "full", (), "no reliable changed-file scope"
    return "studio", tuple(sorted(features)), "known Studio feature changes only"


def git(*arguments, cwd=None):
    return subprocess.run(["git", *arguments], cwd=cwd, check=True, capture_output=True, timeout=30)


def changed_paths(base, head, cwd=None):
    if not all(SHA.fullmatch(value) and value != "0" * 40 for value in (base, head)):
        raise ValueError("missing exact commit SHA")
    # Do not select a subset on a force push, new branch or incomplete history.
    git("merge-base", "--is-ancestor", base, head, cwd=cwd)
    if git("rev-parse", "HEAD", cwd=cwd).stdout.decode().strip() != head:
        raise ValueError("checkout is not the tested commit")
    # Treat a rename as deletion plus addition. A move out of shared code
    # must not become a narrow Studio-only run.
    output = git("diff", "--no-renames", "--name-only", "-z", base, head, "--", cwd=cwd)
    return [os.fsdecode(path) for path in output.stdout.split(b"\0") if path]


def choose(event, ref, base, head, cwd=None):
    scoped_event = event == "pull_request" or (event == "push" and ref.startswith("refs/heads/work/"))
    if not scoped_event:
        return "full", (), "main, manually dispatched or unsupported event"
    try:
        if event == "push":
            if not all(SHA.fullmatch(value) and value != "0" * 40 for value in (base, head)):
                raise ValueError("missing exact commit SHA")
            git("merge-base", "--is-ancestor", base, head, cwd=cwd)
            # Include earlier branch commits, not just the most recent push. A
            # later small change must not hide an unresolved cross-feature change.
            base = git("merge-base", "refs/remotes/origin/main", head, cwd=cwd).stdout.decode().strip()
        paths = changed_paths(base, head, cwd)
    except (OSError, ValueError, subprocess.SubprocessError):
        return "full", (), "changed-file comparison unavailable"
    return classify(paths)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--event", required=True)
    parser.add_argument("--ref", required=True)
    parser.add_argument("--base", default="")
    parser.add_argument("--head", default="")
    parser.add_argument("--github-output", action="store_true")
    args = parser.parse_args()
    mode, features, reason = choose(args.event, args.ref, args.base, args.head)
    print(f"CI mode: {mode}. Features: {', '.join(features) or 'all'}. Reason: {reason}.")
    if args.github_output:
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            output.write(f"mode={mode}\nfeatures={','.join(features)}\n")


if __name__ == "__main__":
    main()
