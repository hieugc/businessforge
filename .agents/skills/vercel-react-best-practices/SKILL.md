---
name: vercel-react-best-practices
description: Use when investigating rendering, request waterfalls, or bundle size in the BusinessForge React/Vite Studio or generated React apps.
license: MIT
---

# Vercel React Best Practices (React/Vite subset)

Run Step 0 of [businessforge-pipeline](../businessforge-pipeline/SKILL.md) first and use [businessforge-senior-react](../businessforge-senior-react/SKILL.md) for project boundaries and evidence. Use the [pinned upstream index](references/upstream.md) to choose only the rule files relevant to the observed problem.

- Request waterfalls: use [independent requests](references/rules/async-parallel.md) without bypassing workspace scoping, cancellation or the existing API gateway.
- Rendering: start with [derived state without effects](references/rules/rerender-derived-state-no-effect.md); measure or reproduce a rendering issue before applying memoization.
- Bundles: use [conditional loading guidance](references/rules/bundle-conditional.md) with Vite-compatible imports and compare the relevant output.

Skip Next.js API routes, RSC, Server Actions, Next.js routing/hydration conventions and `next/dynamic`. Do not add SWR or another dependency merely because an upstream example uses it. The [compiled upstream reference](references/compiled-guide.md) is optional, not a repo instruction file; avoid loading it by default.
