# Frontend Technical Specification — {{TASK_ID}}

## 1. Screen and route
- App: BusinessForge Studio / generated React application
- Route and route params: [TODO]
- Entry point and owning feature folder: [TODO]
- Existing screen/component to reuse: [TODO]
- Supported viewport sizes: [TODO]

- Surface and state of evidence: existing / partial / prototype / proposed.
- Layout preset, dimensions and semantic tokens: [TODO]. Map to the shared UI specification; do not invent a new token scale.
- Exact baseline revision and one proposed visual test/fixture ID: [TODO].

### UI design handoff (OpenPencil route only)

- Route: OpenPencil handoff / direct BUILD. Record why. For direct BUILD,
  mark the remaining fields not applicable.
- Revision binding: task/spec ID and revision or hash; frame revision, document/frame IDs.
- Frames: state or AC ID → viewport, theme, frame ID, export path and SHA-256.
- Existing token/component mapping and reusable assets: record IDs/paths and ownership.
- Review and fallback: reviewer/evidence reference; record a verified local
  export if MCP is unavailable. Missing or stale required exports return to SPEC.
- Verification: link AC IDs to Playwright test/fixture IDs and separate visual
  evidence from expected app/API behavior.

## 2. Component tree
```text
Route
└── Page
    ├── Header / Breadcrumb
    ├── MainContent
    │   ├── QueryState
    │   ├── FormOrTable
    │   └── Empty/Error/Forbidden states
    └── Dialog / Toast
```
Replace every generic node with actual component names and source paths.

## 3. State ownership
| State | Type | Owner | Source | Lifetime | Update function | Reset condition |
|---|---|---|---|---|---|---|
| Selected entity | URL/local/query/session | [TODO] | [TODO] | [TODO] | [TODO] | [TODO] |

Distinguish URL state, server/query state, local form state, session state, and derived state. Do not duplicate server state without a documented reason.

## 4. User actions and function call graph
| Action ID | User action | Component handler | Function | API operation | Success state | Failure state |
|---|---|---|---|---|---|---|
| FE-A01 | | | | | | |

```mermaid
flowchart TD
    USER["User action"] --> HANDLER["Component handler"]
    HANDLER --> VALIDATE["Client validation"]
    VALIDATE --> API["Typed API client method"]
    API --> SERVER["Server authorization + business validation"]
    SERVER --> RESULT["Query cache / URL / local state update"]
```
Replace with actual handlers and API operation IDs.

## 5. API contract
| Operation ID | Client function | Method/path | Request | Response | Permission |
|---|---|---|---|---|---|
| [TODO] | | | | | |

Use canonical OpenAPI/Business IR-derived clients. Do not invent routes or duplicate DTOs.

## 6. Permission matrix
| Role | View | Create | Edit | Delete | Action |
|---|---:|---:|---:|---:|---:|
| [TODO] | | | | | |

UI visibility is not authorization. The API independently enforces every capability.

## 7. Required UI states
Specify initial/loading, empty, success, field validation, API validation, forbidden, not found, stale/conflict (409/412), network/server failure, retry/cancel, and session expiry.

## 8. Accessibility and interaction
- Keyboard order and focus return: [TODO]
- Labels and screen-reader names: [TODO]
- Focus trap for modal: [TODO]
- Error announcement: [TODO]
- Touch target, contrast and motion: [TODO]

## 9. Browser acceptance
| Test ID | Role | Viewport | Action | Expected UI | Expected API/DB effect |
|---|---|---|---|---|---|
| FE-T01 | | | | | |
| FE-T02 | Viewer | | Attempt forbidden mutation | Denied | DB unchanged |
| FE-T03 | Editor | | Valid mutation | Updated after reload | Correct persisted row |

Capture console/network errors and screenshots. Component snapshots alone do not prove a working journey.

## 10. Reuse and ownership

For every standard control, record its shared component path or catalog ID. Do not add native equivalents when Button, FormField, DataTable or Modal covers the need. Before handing off, run `bash scripts/quality/frontend-lint.sh`; new native duplicates are errors. Do not increase the legacy allowance; document an independently reviewed exception or extend the shared component.

| Component/client/hook | Existing path | Reuse or new | Reason | Owner |
|---|---|---|---|---|
| [TODO] | | | | |

## 11. Non-goals and unresolved questions
- [TODO]
