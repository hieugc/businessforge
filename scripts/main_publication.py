#!/usr/bin/env python3
"""Inspect or explicitly publish an already verified commit to configured origin/main.

This local Git adapter does not implement GitHub App installation credentials,
workspace binding, distributed leases or server-side quality-gate attestation.
The caller is responsible for obtaining an independently verified exact commit.
"""
import argparse
import json
import re
import subprocess
from pathlib import Path
from uuid import uuid4

SHA = re.compile(r"[0-9a-f]{40}|[0-9a-f]{64}")
MAIN = "refs/heads/main"

def git(repo, *args, check=True):
    return subprocess.run(["git", "-C", str(repo), *args], check=check,
                          capture_output=True, text=True, timeout=120)

def output(repo, *args):
    return git(repo, *args).stdout.strip()

def validate(repo, base, candidate):
    for name, sha in (("base", base), ("candidate", candidate)):
        if not isinstance(sha, str) or not SHA.fullmatch(sha):
            raise ValueError("Invalid " + name + " commit SHA")
        if output(repo, "cat-file", "-t", sha) != "commit":
            raise ValueError(name + " must identify a commit")
    fetch_urls = output(repo, "remote", "get-url", "--all", "origin").splitlines()
    push_urls = output(repo, "remote", "get-url", "--all", "--push", "origin").splitlines()
    if len(fetch_urls) != 1 or fetch_urls != push_urls:
        raise ValueError("origin fetch and push URLs must match exactly")
    if not ancestor(repo, base, candidate):
        raise ValueError("Candidate must descend from the pinned base")

def ancestor(repo, old, new):
    result = git(repo, "merge-base", "--is-ancestor", old, new, check=False)
    if result.returncode not in (0, 1):
        raise RuntimeError("Unable to determine commit ancestry")
    return result.returncode == 0

def receipt(status, base, candidate, observed=None):
    return {"status": status, "baseSha": base, "commitSha": candidate,
            "observedMainSha": observed}

def inspect(repo, base, candidate):
    validate(repo, base, candidate)
    scratch = "refs/businessforge/inspection/" + uuid4().hex
    try:
        # A per-call ref avoids racing another verifier through shared FETCH_HEAD.
        # Explicit refmap prevents this inspection from updating origin/main.
        git(repo, "fetch", "--no-tags", "--no-write-fetch-head", "--refmap=", "origin", MAIN + ":" + scratch)
        head = output(repo, "rev-parse", "--verify", scratch + "^{commit}")
        if head == candidate:
            return receipt("VerifiedAtHead", base, candidate, head)
        if ancestor(repo, candidate, head):
            return receipt("VerifiedThenAdvanced", base, candidate, head)
        if head == base:
            return receipt("Ready", base, candidate, head)
        return receipt("Conflict", base, candidate, head)
    except (subprocess.CalledProcessError, subprocess.TimeoutExpired, RuntimeError):
        return receipt("Unknown", base, candidate)
    finally:
        try:
            git(repo, "update-ref", "-d", scratch)
        except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
            pass

def publish_verified(repo, base, candidate, verified_commit):
    if verified_commit != candidate:
        raise ValueError("Verified commit must match the exact candidate")
    state = inspect(repo, base, candidate)
    if state["status"] != "Ready":
        return state
    try:
        # Normal push only. Never force, merge, rebase, or retry with a new commit.
        git(repo, "push", "origin", candidate + ":" + MAIN)
    except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
        # A transport error may occur after remote acceptance; inspect before retry.
        pass
    state = inspect(repo, base, candidate)
    if state["status"] == "Ready":
        return receipt("NotPublished", base, candidate, state["observedMainSha"])
    return state

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository", type=Path)
    parser.add_argument("--base", required=True)
    parser.add_argument("--candidate", required=True)
    parser.add_argument("--publish", action="store_true")
    parser.add_argument("--verified-commit")
    args = parser.parse_args()
    if args.publish and not args.verified_commit:
        parser.error("--publish requires --verified-commit from independent build verification")
    result = (publish_verified(args.repository, args.base, args.candidate, args.verified_commit)
              if args.publish else inspect(args.repository, args.base, args.candidate))
    print(json.dumps(result, indent=2))
    if result["status"] not in ("Ready", "VerifiedAtHead", "VerifiedThenAdvanced"):
        raise SystemExit(1)

if __name__ == "__main__":
    main()
