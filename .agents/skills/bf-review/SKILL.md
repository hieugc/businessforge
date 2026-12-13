---
name: bf-review
description: Review assigned BusinessForge task and check its local receipts.
---

# BusinessForge Task Review

Follow the [independent review playbook](../businessforge-pipeline/playbooks/independent-review.md). Match every predicate and receipt to the same candidate; a self-review is not independent.

Use bash scripts/bf-pipeline.sh validate --task TASK-ID for the named task.
Review approved scope, test correctness and the source diff separately.
LOCAL_CHECKS_PASS is not independent acceptance, DONE, or permission to publish.
