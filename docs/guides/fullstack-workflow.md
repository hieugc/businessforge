# BusinessForge fullstack workflow

Start with the task in the [registry](../../tasks/tasks.json) and its [feature contract](../contracts/README.md). Record observable behavior and acceptance cases in the contract, trace them to the versioned Business Definition when generation is involved, then implement and verify the affected layers. Record the result against the same task. [Five-layer source blueprint](../architecture/engine-blueprint.md#five-runtime-layers) · [BusinessForge fullstack skill](../../.agents/skills/businessforge-fullstack/SKILL.md)

| Layer | Check before writing new code |
| --- | --- |
| Business Definition / ModelGen | Find the existing manifest/schema and supported generator path. Record canonical input, profile, output ownership and custom seams. Generate repeated artifacts only if the generator supports the feature; don't hand-edit generated output. |
| .NET / PostgreSQL | Preserve Domain/Application dependency direction. Use existing ASP.NET Core patterns, contracts and workspace-scoped authorization. Review EF migration SQL separately if persistence changes. |
| React / Vite | Reuse Studio feature folders and the shared session client. For UI changes test loading, empty, error and success states as applicable; avoid request waterfalls or unrelated memoization. |
| Verification | Test accepted and rejected cases independently of generated implementation. For generator changes check deterministic output and custom-file preservation. Include exact focused commands and Release results. |

[React patterns from Vercel](https://github.com/vercel-labs/agent-skills#react-best-practices) and [.NET patterns from wshobson](https://github.com/wshobson/agents/blob/main/docs/agent-skills.md) are references, not installed dependencies. Use only relevant React patterns, not Next.js-specific guidance. See [the quality gates](../operations/quality-gates.md) for the standard commands.

## Local code map: Generate → job → artifact

| Step | Source | Boundary |
| --- | --- | --- |
| Studio | [ProjectWorkbench](../../src/BusinessForge.Studio/src/features/business-definition/ProjectWorkbench.tsx) → [session API](../../src/BusinessForge.Studio/src/shared/api/session-api.ts) | `generate()` calls `enqueueGeneration()` with the manifest version and digest. |
| Control API | [GenerationEndpoints](../../src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs) → [GenerationJobRegistry](../../src/BusinessForge.ControlApi/Persistence/GenerationJobRegistry.cs) | Editor POST validates manifest and workspace scope and stores an idempotent job; Viewer reads job/artifact routes. |
| Worker | [Program](../../src/BusinessForge.ControlApi/Program.cs) → [GenerationWorker](../../src/BusinessForge.ControlApi/Workers/GenerationWorker.cs) | When worker services are configured, the default executor emits the pinned manifest. The starter executor is opt-in. |
| Starter generation | [ApplicationStarterGenerationExecutor](../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) → [ApplicationGenerator](../../src/BusinessForge.Engine/Generation/ApplicationGenerator.cs) → [ModelGen](../../src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj) | The starter path calls ModelGen and packages application source; it is not a general production-ready factory. |
| Artifact UI | [GenerationExplorer](../../src/BusinessForge.Studio/src/features/generation/GenerationExplorer.tsx) | Uses the shared session client to inspect or download authorized artifacts. |

Recheck the map against tracked source before using it:

```bash
git grep -n -E 'enqueueGeneration|generation-jobs' -- src/BusinessForge.Studio/src src/BusinessForge.ControlApi/Endpoints
git grep -n -E 'EnableStarterExecutor|executor.GenerateAsync|ApplicationGenerator.Generate' -- src/BusinessForge.ControlApi
git grep -n 'ApplicationGenerator' -- src/BusinessForge.Engine src/BusinessForge.ControlApi
```

No indexing service, agent hooks or hosted upload are needed. GitNexus was not adopted: its [PolyForm Noncommercial license](https://github.com/abhigyanpatwari/GitNexus#license) is outside the [repo's default permissive-only dependency policy](../architecture/generation/oss-first-adr.md).

For the v2 upgrade, see the [Flow contract and script-driven model/view inventory](../architecture/platform/v2-flow-upgrade.md#modelview-inventory-and-generation).
