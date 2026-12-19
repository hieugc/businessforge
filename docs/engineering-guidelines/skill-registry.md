# Skill registry

Reviewed 2026-12-20. Only BusinessForge-authored skills are retained in `.agents/skills` (12 skills: 4 pipeline/mode entrypoints + 8 specialists); deprecated aliases and external vendor duplicates were removed. Agent compatibility: shared workspace `.agents/skills` for Codex and [Antigravity App/CLI](https://antigravity.google/docs/skills/); Claude Code follows `CLAUDE.md` and explicit routed paths. Tested discovery and model effectiveness are separate in [evaluation](skill-evaluation.md).

| Skill | Source | Version | License | Trigger | Dependencies | Status |
| --- | --- | --- | --- | --- | --- | --- |
| [businessforge-pipeline](../../.agents/skills/businessforge-pipeline/SKILL.md) | BusinessForge | Local | Repo-authored | Workflow entry and playbooks | Playbooks | Canonical |
| [businessforge-spec](../../.agents/skills/businessforge-spec/SKILL.md) | BusinessForge | Local | Repo-authored | SPEC mode | Pipeline | Canonical |
| [businessforge-build](../../.agents/skills/businessforge-build/SKILL.md) | BusinessForge | Local | Repo-authored | BUILD mode | Pipeline | Canonical |
| [bf-review](../../.agents/skills/bf-review/SKILL.md) | BusinessForge | Local | Repo-authored | Task review and receipts | Pipeline | Canonical |
| [businessforge-product-design](../../.agents/skills/businessforge-product-design/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | Product, wizard, specification | Pipeline | Canonical |
| [businessforge-ui-engineering](../../.agents/skills/businessforge-ui-engineering/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | Studio/component/a11y | Pipeline | Canonical |
| [businessforge-dotnet-architecture](../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | API, domain/ports and composition | Pipeline | Canonical |
| [businessforge-data-engineering](../../.agents/skills/businessforge-data-engineering/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | EF/PostgreSQL | Pipeline | Canonical |
| [businessforge-code-generation](../../.agents/skills/businessforge-code-generation/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | IR, templates, ZIP | Pipeline | Canonical |
| [businessforge-quality-engineering](../../.agents/skills/businessforge-quality-engineering/SKILL.md) | BusinessForge | Local pack v1 | Repo-authored | Scoped tests, clean-room | Pipeline | Canonical |
| [businessforge-defensive-review](../../.agents/skills/businessforge-defensive-review/SKILL.md) | BusinessForge; [OWASP control reference](https://github.com/OWASP/secure-agent-playbook/tree/65d4efd2cd0b081d52101e9708792b944e4ddebb) | Local pack v1 | Repo-authored; upstream playbook CC-BY-4.0 | Defensive code/AI assurance | Docs only | Canonical |
| [businessforge-fullstack](../../.agents/skills/businessforge-fullstack/SKILL.md) | BusinessForge | Local | Repo-authored | Cross-layer coordination only | Owning specialists | Canonical |

## Execution organization

The [routing map](../../config/agent-pipeline/skill-routing.json) separates entry points and canonical specialists. The [workflow map](../../config/agent-pipeline/workflows.json) links the shared playbooks. Runtime discovery and effectiveness must still be measured separately.
