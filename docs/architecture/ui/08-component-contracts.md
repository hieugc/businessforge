# 08. UI component contracts

**Proposed interfaces** below are documentation only. Reuse existing `StatusMessage`, feature editors and native HTML first. Do not install a component library or invent a new UI framework in the first slice. Accepted Studio boundaries remain in [ADR 0003](../../../architecture/adr/0003-studio-feature-boundaries.md).

## Layering

~~~mermaid
flowchart LR
    T[Design tokens] --> F[Typography · spacing · icon foundation]
    F --> P[Primitives · button · field · status]
    P --> C[Composites · card · table · dialog · tabs]
    C --> V[Owned feature views]
    D[Feature gateway and domain state] --> V
~~~

Direction drawn as supply. At code level Feature → Composite/Primitive → Tokens. Studio primitives live in `src/BusinessForge.Studio/src/shared/ui/`; feature composites may live in their owning feature if coupled to data/rules. Generated equivalents are templates with no runtime Studio import; MCP sticks to native/host semantics and compact layout.

## First-slice typed contracts (proposed, not existing declarations)

~~~ts
type Tone = "neutral" | "success" | "warning" | "error";
type ControlSize = "sm" | "md" | "lg";
type ActionProps = {
  label: string; variant?: "primary" | "secondary" | "quiet";
  size?: ControlSize; disabled?: boolean; busy?: boolean;
  type?: "button" | "submit" | "reset"; onActivate?: () => void;
};
type FieldState = Readonly<{ id: string; label: string; hint?: string; error?: string; required?: boolean }>;
type TextFieldProps = FieldState & {
  value: string; type?: "text" | "password" | "email" | "search";
  autoComplete?: string; readOnly?: boolean; disabled?: boolean;
  onValueChange: (next: string) => void;
};
type PanelProps = { heading?: string; variant?: "surface" | "muted"; children: React.ReactNode };
type TabsProps<Id extends string> = {
  label: string; activeId: Id; items: readonly { id: Id; label: string; disabled?: boolean }[];
  onChange: (id: Id) => void;
};
type CollectionState<T> =
  | { kind: "initial" | "loading" | "empty" | "forbidden"; message: string }
  | { kind: "ready"; rows: readonly T[] }
  | { kind: "error" | "stale"; message: string; retry?: () => void };
~~~

Types above carry presentation only. Use existing input interfaces (`EntityDesignerProps`, `GraphViewsProps`, `ApiValidationDesignerProps`, `ProjectRevisionGateway`, `GenerationExplorerGateway`) for data and interaction. Do not introduce a shared design-system `fetch` port, token storage, duplicate session type, or role logic.

| ID/family | Existing evidence and proposed owner | States / behavior / keyboard / token / acceptance |
| --- | --- | --- |
| DS-01 Foundation: typography/text, semantic color, icon, spacing, divider, container | Existing styled headings and global CSS; proposed Studio token stylesheet + foundational classes. | Heading hierarchy independent from font size. Divider decorative unless semantically meaningful. Static validation RC-01, contrast A-01. |
| DS-02 Actions: Button/IconButton | Existing native buttons and class `button-secondary`; proposed `Button.tsx` in shared UI; icon button only when it has accessible name. | Busy/disabled suppress repeat activation, proper native `type`; keyboard Enter/Space, 40px default/44 touch, focus token. S-01/S-02/RC-02. |
| DS-03 Actions: Dropdown/Menu/Toolbar | Native actions today. Proposed accept a list of action IDs, labels and availability; toolbar retains independent Tab controls in v1. | Icon-only item requires accessible name. If popover implemented later, Escape closes and returns focus; no custom menu in first slice. A-03. |
| DS-04 Forms: Input/Textarea/Select/Checkbox/Radio/Switch/DatePicker/FileUpload/ValidationMessage | Existing native fields; proposed `FormField.tsx` label/control/description association; reuse native controls. Switch or date control only when feature requires it; upload only Guide JSON/approved extension UI, never arbitrary file access. | Use control border/focus; associate error/help via `aria-describedby`, disabled distinct from readonly. Error no auto-clearing other fields. S-01/S-04/S-05. |
| DS-05 Data display: Card/Table/Badge/Avatar/Tooltip/Statistics/Progress/Empty | Native article, table and status UI. Proposed `Panel.tsx` and feature-owned typed table; no global data-table stack in v1. Avatar and Tooltip deferred unless genuinely needed. | Card aria label follows heading, table caption and header scope, live status only meaningful changes, progress indeterminate only when appropriate, indicator uses text and color. S-02/S-11/S-12. |
| DS-06 Navigation: Header/Sidebar/Breadcrumb/Tabs/Pagination/Navigation Menu | App header and native preset; proposed breadcrumbs and tabs retain navigation callbacks; reuse generated shell responsive menu. Sidebar backlogged, pagination feature/API-dependent. | Active tab with accessible selected state, arrows/Home/End where tab pattern used, selected background token, no invented route. A-02/G-01. |
| DS-07 Feedback: Modal/Dialog/Drawer/Toast/Loading/Error/Confirmation | Existing `StatusMessage({kind,message})` in [shared UI](../../../src/BusinessForge.Studio/src/shared/ui/StatusMessage.tsx); native `dialog` for a scoped confirm later. Drawer and toast deferred. | `status` for normal changes, `alert` only important error, status stays beside owning controls. Modal traps focus, Escape cancels and focus returns. One explicit confirm for destructive changes; none introduced here. A-03/S-03. |
| DS-08 Developer UI: CodeViewer/JSONEditor/GraphCanvas/Node/Edge/PropertyInspector/DiagnosticPanel/ExecutionTimeline/DiffViewer | Reuse existing feature components `GraphViews`, `EntityDesigner` and `RevisionComparison`. Timeline is proposed only for validated generation artifact phases. | Feature types stay owned locally. Keyboard alternate ordered list/form; mono and neutral surfaces for code, line wrapping toggle, volume limits and no raw HTML injection. S-04/S-06/S-08/S-09/S-11. |

Use [05](05-studio-screen-specifications.md) layout presets and [09](09-accessibility-responsive.md) state behavior. New primitives go through fixture/spec review and a browser test before rollout to more than one feature.
