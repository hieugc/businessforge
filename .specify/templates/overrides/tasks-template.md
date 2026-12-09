---
description: "BusinessForge tasks grouped by independently testable user story"
---

# Tasks: [FEATURE NAME]

**Input**: `spec.md`, `plan.md` and applicable design artifacts for this feature.

Use exact file paths and this format: `- [ ] T001 [P] [US1] ...`. Use `[P]` only for tasks that can run independently on distinct files. Replace all examples with actual tasks. Do not create placeholder implementation tasks for unaffected layers.

## Setup and Blocking Prerequisites

[Reuse/package/template confirmation; prerequisites shared across multiple stories, only if needed.]

## User Story [US1]: [Outcome]

**Independent acceptance**: [Scenario from the spec and exact verification command.]

1. Add or identify an independent acceptance test and applicable contract/negative cases before implementation. Reuse an existing test if it actually exercises the changed behavior.
2. Define or validate the canonical Business Definition/IR or API contract. Reuse existing generator/template support before writing custom scaffolding.
3. Implement in dependency order for affected layers: model/schema → persistence and reviewed migration → application/API and authorization → shared typed client → Studio feature.
4. Check end-to-end behavior and record outputs. For generation, compare two equivalent runs and confirm custom-owned files are preserved. Mark out-of-scope layers N/A with a reason.

## Final Verification

- [ ] Run the focused tests and relevant lint/build gates listed in `plan.md`.
- [ ] Run `bash scripts/verify.sh` before committing; record pass/fail/skips and the verified revision.
- [ ] Review generated diffs and update documentation for changed contracts or workflow.
