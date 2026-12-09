# ADR 0003: Feature-first Studio and reusable visual designers

**Status:** Accepted for the existing Studio SPA.

## Context

The mount file contained session, sign-in and workspace dashboard concerns.
The Workbench mixed API requests, immutable revision history and model forms.
Reusing the forms should not also require duplicating authentication or saves.

## Decision

Keep React, TypeScript, Vite and CSS. Use a feature-first structure with a
container/presenter boundary for visual designers and a typed command boundary
for pure draft edits. Do not add a router, global state library or UI kit just
to move existing responsibilities.

- `app/main.tsx` only mounts the app. `App` owns the in-memory session and
  composes sign-in and workspace screens.
- `ProjectWorkbench` composes tabs. `useProjectDraft` owns undo/redo, dirty
  state, permissions, immutable saves and generation gating.
- `ProjectRevisionGateway` defines load, commit and enqueue. Its adapter
  delegates to the existing session API. The server still enforces permissions,
  stale-revision conflicts and canonical manifest acceptance.
- `EntityDesigner` receives a model plus typed edit callbacks. Model commands
  return a new draft or a diagnostic without network effects. `RelationshipGraph`
  only needs entities and relationships.
- Share feature-independent primitives in `shared/ui` after a second caller
  exists. For generator-owned UI, reuse the generator template rather than edit
  or copy emitted files.

Dependency direction: `app → business-definition → entity-designer → shared/ui`
and `business-definition → shared transport → ControlApi`. A reverse feature
dependency or transport import from the entity designer fails architecture tests.

## Consequences

Another screen can reuse a designer by providing the model and edit handler;
storage remains the caller's decision. Preserve CSS classes, browser URLs and
API contracts in this refactor. Add workflow designer and code explorer as
slices when runnable contracts exist, not empty parallel implementations.
