# Task Contract — BF-COMPONENT-CATALOG-01

Status: DRAFT
- **Existing (`PARTIAL`)**: `Button`, `FormField`, `Panel`, `Tabs`, `StatusMessage`, `AppShell`, `ThemePicker`, `BrandLogo`, `Icon`, `Badge`, `EmptyState`, `PageHeader` in Studio; `CreateForm`, `EditForm`, `QueryShell`, `PermissionActions`, `ResourceScreens` in ModelGen templates.
- **Proposed Additions**: `DataTable`, `Select`, `DatePicker`, `Modal`/`Drawer`, `Dashboard`, `Charts`, `Kanban`, `RichTextEditor`, `FileUpload`, `WorkflowCanvas` — each registered with `{ id, version, category, propsSchema, tokens, a11yRole, license, runtimeScope: 'studio' | 'generated' }`.
- **Rule**: No shared package may bundle Studio internals into Generated App ZIPs.
