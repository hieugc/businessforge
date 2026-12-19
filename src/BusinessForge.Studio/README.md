# BusinessForge Studio

React 19 + TypeScript + Vite single-page UI. Styling uses plain CSS. Run
`pnpm install --frozen-lockfile --ignore-scripts` and `pnpm run dev` from this folder; the dev server proxies `/api`
to ControlApi on port 5070.

- `src/app/` mounts and composes routes/screens. The app owns the in-memory session.
- `features/business-definition/` owns draft history, revisions and generation
  eligibility; `ProjectRevisionGateway` reuses the shared transport.
- `features/entity-designer/` owns reusable UI and immutable model commands.
  It takes a model and typed callbacks, never a token or API client.
- `shared/ui/` is for feature-independent primitives, such as `StatusMessage`.
- Compiler-owned files under `src/generated/` and feature `generated/` folders
  must be changed by their generator.

See the [Studio architecture decision](../../docs/architecture/adr/0003-studio-feature-boundaries.md).
