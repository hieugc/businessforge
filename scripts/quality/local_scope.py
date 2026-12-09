#!/usr/bin/env python3
"""Deterministic local pre-push test plan derived from exact committed paths."""
import argparse
import json
import os
import re
import subprocess

from ci_scope import classify as classify_studio

SHA = re.compile(r"[a-f0-9]{40}")
DOC_ROOTS = ("docs/", "specs/")

CRM_SLICE = {
    "scripts/crm_lead_crud_binding.py",
    "scripts/crm_lead_crud_contract.py",
    "src/BusinessForge.ModelGen/templates/backend/CrmLeadCrudEndpoints.cs.txt",
    "tests/Integration/generated_crm_lead_crud_smoke.py",
    "tests/Unit/test_crm_lead_crud_contract.py",
}
QUALITY_SLICE = {
    ".githooks/pre-push", "scripts/quality/local_scope.py",
    "scripts/quality/run-scoped-push.sh", "tests/Unit/test_local_scope.py",
}


def is_docs(path):
    return path in ("README.md", "AGENTS.md", "tasks/tasks.json") or (
        path.startswith(DOC_ROOTS) and path.endswith((".md", ".json")))


def classify(paths):
    files = {path for path in paths if not is_docs(path)}
    if not paths:
        return "full", (), "no reliable changed-file scope"
    if not files:
        return "docs", (), "documentation and task registry only"
    if files <= QUALITY_SLICE:
        return "quality", (), "test-selector and hook changes only"
    if files <= CRM_SLICE:
        return "crm-lead", (), "CRM Lead contract and known runtime slice"
    mode, tags, _ = classify_studio(files)
    if mode == "studio":
        return mode, tags, "known Studio feature changes only"
    return "full", (), "shared or unclassified files; no safe narrower dependency map"


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, timeout=20).stdout


def choose(base, head):
    try:
        if not all(SHA.fullmatch(v) and v != "0" * 40 for v in (base, head)):
            raise ValueError("Both exact revisions required")
        git("merge-base", "--is-ancestor", base, head)
        diff = git("diff", "--no-renames", "--name-only", "-z", base, head, "--")
        return classify([os.fsdecode(path) for path in diff.split(b"\0") if path])
    except (ValueError, OSError, subprocess.SubprocessError):
        return "full", (), "cannot verify the exact changed-file comparison"


CASES = {
    "docs": ("Hợp đồng task và ranh giới kiến trúc vẫn hợp lệ sau đổi docs hoặc registry.",),
    "quality": ("Chọn đúng profile từ các đường dẫn đổi; file dùng chung vẫn mở rộng test.",
                "Hook kiểm snapshot đúng commit và chặn kết quả không đạt."),
    "crm-lead": ("OpenAPI khớp manifest; DTO không nhận owner/status.",
                 "CRM HTTP/PostgreSQL: create, paging ổn định, phân quyền, ETag cạnh tranh và không xóa Contact."),
    "studio": ("Build Studio và kiểm session/API cùng các workflow UI liên quan."),
    "full": ("Build Release, lint, kiến trúc, contracts, API, các bộ sinh code và PostgreSQL.",
             "Chạy rộng vì diff có phần dùng chung hoặc chưa đủ thông tin để thu hẹp."),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", required=True)
    parser.add_argument("--head", required=True)
    parser.add_argument("--shell", action="store_true")
    args = parser.parse_args()
    mode, tags, reason = choose(args.base, args.head)
    if args.shell:
        print(mode, ",".join(tags) or "-")
        return
    print(json.dumps({"base": args.base, "head": args.head, "profile": mode, "features": tags,
                      "reason": reason, "testCases": CASES[mode]}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
