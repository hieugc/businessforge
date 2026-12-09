---
name: businessforge-fullstack
description: Plan, implement, or review a BusinessForge feature across Business Definition or IR, ASP.NET Core, PostgreSQL, and React Studio. Use when changing a model, API, generated starter, or Studio workflow.
---

1. Read `AGENTS.md` and `docs/16-fullstack-workflow.md`. Use the code-map commands there to trace an existing vertical slice before editing.
2. Keep Spec Kit as the sole spec/plan/tasks workflow. Follow the repo's fullstack template overrides. Use test-first and debug techniques without creating a parallel planning workflow.
3. Reuse approved framework capabilities, existing generators, or templates first. Keep generated and custom ownership separate. A control-plane endpoint is not automatically part of a generated application.
4. For .NET, preserve layer direction, workspace authorization and contract behavior. For PostgreSQL changes, generate and review migrations separately. For React/Vite, use the shared session client and existing feature folder; handle loading, empty, failure and success without speculative Next.js patterns.
5. Prove the affected behavior with an independent test, repeat generation when relevant, and report exact Release commands and results.
