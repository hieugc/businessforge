# Frontend

Authority: [UI architecture](../architecture/ui/02-ui-architecture.md), [design system](../architecture/ui/03-design-system.md), [a11y and responsive](../architecture/ui/09-accessibility-responsive.md), [Studio contract](../contracts/frontend-studio.md).

- Keep the entry shell for composition, business behavior in its feature, shared UI dependency-free from app/features, and the existing API gateway for server access. Avoid copying backend DTOs and generated clients.
- Keep Project/revision across Designer, ERD and Generation. Separate read-only ERD, editable runtime Flow, and build DAG. Treat panel design guidance as target UX, not evidence that the UI is shipped.
- Design loading, empty, denied, conflict and failure states separately. Verify keyboard, focus, narrow layout, VI/EN and light/dark/system per affected interaction. Screenshot alone does not prove behavior.
- Use approved React/Vite and pnpm. No Next.js/RSC claims, UI library, new font or visual framework solely because an example recommends it.
