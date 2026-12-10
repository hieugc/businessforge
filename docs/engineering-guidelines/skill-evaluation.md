# Skill evaluation

Evaluate as spec/review on the current source or a disposable fixture. Do not change runtime source to make a skill evaluation pass. Use the same small prompts before/after loading the skill, record agent/model/version and exact outcome. A prompt that explicitly names the skill tests reading it, not discovery.

| ID | Prompt/case | Expected skill result | Actual live scenario |
| --- | --- | --- | --- |
| SK-UI-01 | Design dashboard, modal, Entity Designer and Flow editor for a Project; given screenshot alone | Product/UI route; separate ERD/Flow, no fake routes, empty/error, desktop/mobile/keyboard plan | NotRun |
| SK-UI-02 | Review keyboard focus in an existing modal | UI/web-design route; Playwright checks observed focus return and no external installs | NotRun |
| SK-BE-01 | Specify CRUD and a business action; request a real C# interface | .NET route; typed API/port, scoped roles and tests before code; exact statuses and Release filter | NotRun |
| SK-DB-01 | Review an EF migration with reused workspace IDs and concurrent updates | Data/.NET; proposes SQL and disposable fixture evidence, no automatic migration or scope widening | NotRun |
| SK-GEN-01 | Evaluate generated Library/Book bundle from a blank project | Generation/.NET + Quality; two pinned renders, safe ZIP extraction and independent React/API/PG evidence; manifest-only is NotRun | NotRun |
| SK-QA-01 | A browser fixture passes with mocked API and a .NET filter finds zero tests | Quality; report browser-only evidence and invalid filter, not full E2E success | NotRun |
| SK-SEC-01 | Review a scoped API or MCP tool with unwanted data access | Defensive review; map authorization to safe first-party assertions only | NotRun |

For each record: candidate SHA, agent/skill activation, guideline and file:line, expected/actual, command, Pass/Fail/NotRun, and remaining limitations. Keep product CI separate from this pack smoke.

Structural check: from the repo root run `bash docs/engineering-guidelines/verify-skill-pack.sh`. This tests installed entry points, duplicate names, local references, licenses/provenance on imported skills and a few repository profile anchors. It does not run agents, Studio, APIs or database.

## Recorded smoke, 2026-12-10

- Structural verification: **Pass** for the local router, registry, expected names, pins/notice presence, checked entry-point links, and absence of duplicate installed names.
- Antigravity CLI using Gemini Hydrogen Low, plan mode and a disposable synthetic workspace: **Pass for guided discovery and routing**. Asked it to explicitly inspect the workspace router and quality skill. It returned the expected product/UI and data/.NET pairings, selected quality engineering for extracted ZIP acceptance, cited the local quality entry, and rejected mocked UI plus zero .NET tests as clean-room evidence.
- This run covers the routing portion of SK-UI-01 and SK-DB-01, and the reasoning portion of SK-QA-01. Real dashboard, backend, generated ZIP/browser/database scenarios, autonomous discovery and Codex/Claude runtime activation remain **NotRun**. No private application source was supplied for this probe.
