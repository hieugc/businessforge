# Frontend Technical Specification — BF-GUIDE-MODAL-01

## 1. Screen and route
- App: BusinessForge Studio
- Surfaces: `WorkspaceDashboard` and `ProjectWorkbench` headers trigger `GuideModal` without route changes.
- Elevation & tokens: uses `--bf-z-dialog` (`40`), `--bf-color-surface`, `--bf-radius-lg`, `--bf-shadow-2`.

## 2. Component tree
```text
WorkspaceDashboard / ProjectWorkbench
├── Header button ("Hướng dẫn (3D)")
└── GuideModal (<dialog aria-modal="true" aria-labelledby="guide-modal-title">)
    ├── Modal header (title + Close button)
    └── UserGuideWorkbench (3D canvas + steps + GuideEditorPanel)
```

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| `guideOpen` | `boolean` | `WorkspaceDashboard` / `ProjectWorkbench` | Trigger button / Escape | Component mount | `setGuideOpen` | Close button, Escape, backdrop click |
| `initialSectionId` | `string` | `resolveInitialSectionId` | Active tab/context | Modal open | Derived | Section selection |

## 4. Accessibility, spotlight & button-pointing interaction
- Uses native `<dialog>` `showModal()` so focus is trapped inside the modal, `Escape` closes it, and focus returns to the triggering button on close.
- When the active `GuideStep` defines `targetSelector` (e.g. `[data-guide-id="refresh-projects"]`, `[data-guide-id="create-project"]`, `[data-guide-id="open-studio"]`, `[data-guide-id="save-revision"]`), `GuideModal` locates the button via `document.querySelector`, scrolls it into view, renders a spotlight ring + directional arrow/callout pointing to that button's `DOMRect`, and falls back to centered modal layout if the element is not mounted.
- Modal max width `min(1120px, 94vw)`, max height `90vh`, internal scroll for long step/editor content.
- `GuideScene3D` canvas resizes when modal opens.
