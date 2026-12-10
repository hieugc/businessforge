---
name: businessforge-ux
description: Design or review BusinessForge Studio and generated-app UX, onboarding, Flow canvas, components, Light/Dark/System, VI/EN, and accessibility.
---

# BusinessForge UX

Follow repository AGENTS.md and businessforge-pipeline. Confirm whether the user requests review, specs, or implementation. Do not change business rules, permissions, API shape, or dependencies as a side effect of a UX recommendation.

1. Inspect the affected feature and the current spec. Distinguish Studio authoring, standalone generated applications, and package delivery.
2. Reuse the global UI/UX Pro Max skill when installed: Antigravity `$HOME/.gemini/config/skills/ui-ux-pro-max/SKILL.md`; Codex `$HOME/.codex/skills/ui-ux-pro-max/SKILL.md`. Read only relevant guidance. If absent, use the repo UI blueprint and tokens; do not auto-install packages.
3. Reuse existing components and semantic tokens. Generated apps run without Studio. CRM, HRM, and Inventory are sample data, not UI modes.
4. For Generation Explorer, separate **Xuất định nghĩa** from **Sinh app .NET + React**. A completed JSON export is not a runnable app. Offer ZIP download only for a matching archive artifact.
5. For Flow, show palette → canvas → inspector → diagnostics/trace. Label operand, operator, and branch choices. Provide keyboard/touch alternatives; do not promise an unwired operation.
6. Cover loading, empty/error/forbidden, retry, focus, effective contrast, and VI/EN labels. Deliver a simple interaction diagram, component reuse decision, and scoped tests. Mark unrun or proposed behavior explicitly.

[UI/UX Pro Max, pinned upstream](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill/tree/7a2be2524d438f1b9518172cdefcafde63d8ef9a/.claude/skills/ui-ux-pro-max) (MIT). Upstream helpers stay outside the repository; they are not dependencies of the app, tests, hooks, or CI.
