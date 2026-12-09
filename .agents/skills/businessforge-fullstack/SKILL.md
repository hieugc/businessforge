---
name: businessforge-fullstack
description: Plan, implement, or review a BusinessForge feature across Business Definition or IR, ASP.NET Core, PostgreSQL, and React Studio. Use when changing a model, API, generated starter, or Studio workflow.
---

1. Read `AGENTS.md` and `docs/guides/fullstack-workflow.md`. Use the code-map commands there to trace an existing vertical slice before editing.
2. Read the registry task and its feature contract in docs/contracts/. Record requirements and acceptance cases there. Follow the five runtime layers in the source blueprint and record verified status in tasks/tasks.json.
3. Reuse approved framework capabilities, existing generators, or templates first. Keep generated and custom ownership separate. A control-plane endpoint is not automatically part of a generated application.
4. For .NET, preserve layer direction, workspace authorization and contract behavior. For PostgreSQL changes, generate and review migrations separately. For React/Vite, use the shared session client and existing feature folder; handle loading, empty, failure and success without speculative Next.js patterns.
5. Prove the affected behavior with an independent test, repeat generation when relevant, and report exact Release commands and results.
