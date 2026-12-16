# Start here: BusinessForge agent context

This page is the versioned starting point for Codex, Antigravity and Dot.
For a new session, read the paths below instead of replaying chat. Always
record the current commit and inspect local changes; this guide does not
assert a clean checkout or current release status.

| Need | Canonical location |
| --- | --- |
| Product intent, fixtures, constraints and references | [Business baseline](../architecture/business-baseline.md) |
| Shared implementation style | [Code style and architecture checks](code-style.md) |
| Rules and code placement | [AGENTS](../../AGENTS.md) and [source ownership map](../architecture/engine-blueprint.md#platform-source-map) |
| Assigned scope and expected behavior | [Task registry](../../tasks/tasks.json) and [feature contracts](../contracts/README.md) |
| Open a task or leave a check receipt | [Shared agent pipeline](agent-pipeline.md) |
| Actual build, generation and quality commands | [CLI](cli.md) and [quality gates](../operations/quality-gates.md) |
| Where repository configuration lives | [Config map](../../config/README.md) |
| What dependencies are allowed | [Policy](../../config/dependencies/dependency-policy.json) and [reference inventory](dependencies.md) |
| Proof needed to publish | [Acceptance](../operations/acceptance.md), never a status label alone |

For Support adoption, verify the local reference with `bash scripts/bootstrap/clone-references.sh --support-studio`. Under `references/support_businessforge/`, read `src/` for React source to port, `docs/frontend/` for UX and backend handoffs, `references/stitch/` for original designs, and `docs/frontend/acceptance/` for screenshots and prototype evidence. Keep the clone out of Git and build inputs. [Scope and pinned visual baseline](../specs/BF-STUDIO-UI-01/support-adoption.md)

At handoff, record **task ID, base/candidate SHA, business manifest and
contract paths, owned files, observed commands and results, gaps, and the
next action** in the existing task/evidence location. Do not clone the
backlog or put credentials in docs. A proposal, declaration, generated code
and tested behavior are four different evidence levels.

Codex can start with the [shared skill](../../.agents/skills/businessforge-pipeline/SKILL.md);
Antigravity has the [workspace task skill](../../.agents/skills/bf-task/SKILL.md).
Both use the same canonical files. Local task state is deliberately ignored
by Git; share reviewed artifacts explicitly if a second machine needs them.
