# Engineering principles

Canonical policy: [AGENTS](../../AGENTS.md), [shared context](../guides/agent-context.md), [agent pipeline](../guides/agent-pipeline.md) and [dependency decision](../architecture/generation/dependency-and-generation-policy.md). This directory routes to those sources; it does not replace them.

1. Derive acceptance from Business Definition and the agreed spec. Record an AC ID, input, observable outcome, and owner. CRM, HRM and Inventory are fixtures, not product modes.
2. Start from the existing typed contract and a matching slice. Search approved framework features, generators and templates before proposing new dependencies or hand-written repeats.
3. Cross-layer change: contract/interface → failing acceptance test → implementation → focused checks → handoff. Spec-only requests do not edit runtime. Do not move architecture or scope without approval.
4. Test claims must identify the candidate, boundary, test IDs, expected/actual and Pass/Fail/NotRun. A build, mocked browser or DONE marker is not business acceptance.
