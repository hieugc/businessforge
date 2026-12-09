#!/usr/bin/env python3
"""Local candidate staging adapter. Never pushes; only stages a fresh generated-apps directory.

Use with an operator-trusted origin and a starter verified by the generation worker.
Receipts are local evidence, not a replacement for server-side approval or distributed leases.
"""
import argparse
import hashlib
import json
import re
import shutil
import subprocess
from pathlib import Path
from generation_artifacts import verify_inventory

SHA = re.compile(r"[0-9a-f]{40}|[0-9a-f]{64}")
DEST = re.compile(r"generated-apps/[a-z][a-z0-9_]*")
GENERATION = re.compile(r"BF-[A-Za-z0-9_-]+-[0-9]{6,}")

def git(repo,*args,binary=False):
    return subprocess.run(["git","-C",str(repo),"-c","core.hooksPath=/dev/null",*args],
        check=True,capture_output=True,text=not binary,timeout=120).stdout

def checkout(origin,base,target):
    target = target.absolute()
    if not SHA.fullmatch(base):
        raise ValueError("Invalid base SHA")
    if target.exists() or target.is_symlink():
        raise ValueError("Snapshot target already exists")
    target.mkdir(parents=True)
    try:
        git(target.parent,"clone","--no-local","--no-checkout","--single-branch","--branch","main","--no-tags","--",origin,str(target))
        observed=git(target,"rev-parse","refs/remotes/origin/main").strip()
        if observed != base:
            raise ValueError("Origin main differs from pinned base")
        git(target,"checkout","--detach",base)
        if git(target,"rev-parse","HEAD").strip()!=base or git(target,"status","--porcelain","--untracked-files=all").strip():
            raise ValueError("Snapshot is not a clean pinned checkout")
        return target
    except BaseException:
        shutil.rmtree(target)
        raise

def staged_diff(repo):
    return git(repo,"diff","--cached","--binary","--no-ext-diff",binary=True)

def stage_starter(repo,source,relative):
    if not DEST.fullmatch(relative):
        raise ValueError("Destination must be a fresh generated-apps/<project> directory")
    if git(repo,"status","--porcelain","--untracked-files=all").strip():
        raise ValueError("Snapshot must be clean before generation")
    record=json.loads((source/"reports/source-inventory.json").read_text())
    if verify_inventory(source,record):
        raise ValueError("Starter does not match its inventory")
    build=json.loads((source/"reports/release-build.json").read_text())
    architecture=json.loads((source/"reports/architecture-report.json").read_text())
    if build.get("configuration")!="Release" or build.get("backend")!="passed" or build.get("frontend")!="passed" or architecture.get("status")!="Passed":
        raise ValueError("Starter has no passing Release and conformance receipts")
    parent=repo/"generated-apps"
    dest=repo/relative
    if parent.is_symlink() or dest.exists() or dest.is_symlink():
        raise ValueError("Refusing to overwrite existing source")
    if source.resolve().is_relative_to(repo.resolve()):
        raise ValueError("Starter must be outside the target checkout")
    # Reject an intentionally ignored export directory before copying any bytes.
    ignored = subprocess.run(["git", "-C", str(repo), "check-ignore", "--quiet", "--", relative],
                             capture_output=True, timeout=30)
    if ignored.returncode == 0:
        raise ValueError("Destination is Git-ignored in the target repository")
    if ignored.returncode != 1:
        raise ValueError("Unable to validate destination ignore policy")
    # Only a new directory is staged; no custom path is modified or deleted.
    shutil.copytree(source,dest)
    git(repo,"add","--",relative)
    names=set(filter(None,git(repo,"diff","--cached","--name-only","-z").split("\0")))
    expected={relative+"/"+p for p in record["files"]} | {relative+"/reports/source-inventory.json"}
    if names != expected:
        raise ValueError("Staged file set does not match the verified source inventory")
    diff=staged_diff(repo)
    if not diff:
        raise ValueError("No staged source")
    return {"paths":sorted(names),"diffSha256":hashlib.sha256(diff).hexdigest()}

def commit_candidate(repo,base,diff_sha,generation_id):
    if not SHA.fullmatch(base) or not GENERATION.fullmatch(generation_id):
        raise ValueError("Invalid base or generation ID")
    if git(repo,"rev-parse","HEAD").strip()!=base:
        raise ValueError("Snapshot base changed")
    diff=staged_diff(repo)
    if hashlib.sha256(diff).hexdigest()!=diff_sha or not diff:
        raise ValueError("Staged diff changed or empty")
    if git(repo,"diff","--name-only").strip() or git(repo,"ls-files","--others","--exclude-standard").strip():
        raise ValueError("Unstaged source is present")
    paths=list(filter(None,git(repo,"diff","--cached","--name-only","-z").split("\0")))
    if not all(len(p.split("/"))>2 and DEST.fullmatch("/".join(p.split("/")[:2])) for p in paths):
        raise ValueError("Staged paths are outside generated-app ownership")
    if len({"/".join(p.split("/")[:2]) for p in paths}) != 1:
        raise ValueError("Candidate must own exactly one generated application")
    # No tracked files may be updated/deleted by this initial-create adapter.
    changes=git(repo,"diff","--cached","--name-status","--no-renames").splitlines()
    if not all(line.startswith("A\t") for line in changes):
        raise ValueError("Initial candidate may only add new files")
    git(repo,"-c","commit.gpgsign=false","commit","-m","["+generation_id+"] Generate application starter",
        "-m","BusinessForge-Generation-ID: "+generation_id)
    sha=git(repo,"rev-parse","HEAD").strip()
    if git(repo,"rev-parse","HEAD^").strip()!=base:
        raise ValueError("Candidate parent mismatch")
    return {"status":"CandidateCreated","generationId":generation_id,"baseSha":base,
            "commitSha":sha,"diffSha256":diff_sha,"pushed":False}

def create_candidate(origin, base, target, source, relative, generation_id):
    """Own only a new pinned checkout; discard it if staging or commit fails."""
    work = checkout(origin, base, target)
    identity = work.stat()
    try:
        staged = stage_starter(work, source, relative)
        return commit_candidate(work, base, staged["diffSha256"], generation_id)
    except BaseException:
        if not work.is_symlink() and work.exists():
            current = work.stat()
            if (current.st_dev, current.st_ino) == (identity.st_dev, identity.st_ino):
                shutil.rmtree(work)
        raise


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--origin",required=True)
    parser.add_argument("--base",required=True)
    parser.add_argument("--checkout",type=Path,required=True)
    parser.add_argument("--source",type=Path,required=True)
    parser.add_argument("--destination",required=True)
    parser.add_argument("--generation-id",required=True)
    args=parser.parse_args()
    print(json.dumps(create_candidate(args.origin, args.base, args.checkout, args.source,
                                      args.destination, args.generation_id), indent=2))
