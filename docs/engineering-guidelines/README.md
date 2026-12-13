# BusinessForge engineering skill router

Read [AGENTS.md](../../AGENTS.md) and run the correct entry check in [businessforge-pipeline](../../.agents/skills/businessforge-pipeline/SKILL.md) before implementation. For a generic backlog request, start with `bash scripts/bf-pipeline.sh triage`; for a named spec use `triage --spec <ID>`. Follow recorded scope, ownership and gates. Skill text does not authorize editing, new dependencies, external services or releases.

Use the [machine-readable routing map](../../config/agent-pipeline/skill-routing.json) and [workflow map](../../config/agent-pipeline/workflows.json) as context selectors. These maps describe agent-guided execution; the existing CLI does not parse them yet. Prefer the canonical route over legacy aliases.

Route by requested outcome, not by filenames mentioned in examples. If a task spans layers, load the primary route first, then the smallest additional route needed. Do not load every skill or full reference tree. Legacy `bf-task`, `businessforge-ux`, `businessforge-senior-dotnet` and `businessforge-senior-react` are explicit-name compatibility aliases only; never auto-select them. `businessforge-fullstack` is a narrow cross-layer coordination skill, not a duplicate technical rulebook.

| Task | Required project skills | Read first / optional reference |
| --- | --- | --- |
| Design UI, product flow or wizard | [Product design](../../.agents/skills/businessforge-product-design/SKILL.md) + [UI engineering](../../.agents/skills/businessforge-ui-engineering/SKILL.md) | [Frontend](frontend-guidelines.md); frontend-design for visual direction |
| Review UI, a11y or responsiveness | [UI engineering](../../.agents/skills/businessforge-ui-engineering/SKILL.md) | [Frontend](frontend-guidelines.md); web-design-guidelines |
| API, typed interface, use case or worker | [.NET architecture](../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) | [Backend](backend-guidelines.md); dotnet-webapi for HTTP |
| PostgreSQL, EF, migration or concurrency | [Data engineering](../../.agents/skills/businessforge-data-engineering/SKILL.md) + [.NET architecture](../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) | [Database](database-guidelines.md); EF query or generic PostgreSQL reference |
| Emitter, IR, template, regeneration or ZIP | [Code generation](../../.agents/skills/businessforge-code-generation/SKILL.md) + [.NET architecture](../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) | [Generation](code-generation-guidelines.md); target-authoring/template-validation only for their own input |
| Tests, UI checks, architecture or clean-room evidence | [Quality engineering](../../.agents/skills/businessforge-quality-engineering/SKILL.md) | [Testing](testing-guidelines.md); .NET filter syntax if needed |
| Security review | [Defensive review](../../.agents/skills/businessforge-defensive-review/SKILL.md) + [.NET architecture](../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) for backend | [Security](security-guidelines.md); first-party scope only |
| Cross-layer integration (two or more real boundaries) | [Fullstack coordination](../../.agents/skills/businessforge-fullstack/SKILL.md) + current owning specialist | [Fullstack code map](../guides/fullstack-workflow.md) |
| Technical spec | [Product design](../../.agents/skills/businessforge-product-design/SKILL.md) + owning technical skill | [Architecture](architecture-guidelines.md) and [engineering principles](engineering-principles.md) |

[Compatibility](technology-compatibility.md) · [Review checklist](code-review-checklist.md) · [Registry](skill-registry.md) · [Evaluation](skill-evaluation.md)

Codex and Antigravity: repo-local entry points under `.agents/skills/`; restart/reload and verify discovery in your runtime. Claude Code: [CLAUDE.md](../../CLAUDE.md) imports repo instructions; if a runtime does not discover the shared directory, read the linked SKILL.md by path. No duplicate global install is required.
