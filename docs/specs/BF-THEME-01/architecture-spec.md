# Architecture and Ownership Specification — BF-THEME-01

## Placement and verification

Source `business/presentation/tokens-v1.json`; Engine projection; Studio stylesheet under current `shared/design-system`; standalone template mirrors and generated `frontend/src/generated/tokens.css`.

## Actual project graph

~~~mermaid
flowchart LR
  J[Canonical JSON] --> R[Engine renderer]
  R --> S[Studio CSS snapshot]
  R --> T[Standalone snapshot]
  T --> F[Generated QueryShell]
~~~

## Dependency matrix

Studio loads only local CSS. Generated frontend gets standalone bytes at generation time; runtime imports of Studio are forbidden.

## Ownership

JSON is handwritten canonical input. CSS snapshots are derived and never hand-edited. Shell styling may consume variables; Custom folders stay independently owned.

## Impact graph

Change set: JSON, Engine CLI/FrontendGeneration and QueryShell, Studio shell control token, snapshots and tests. No API/Domain/DB changes.

## Required checks

Renderer negative tests, check-only CSS drift, build/lint Studio, generated starter verification and inventory. Do not represent a local report as release.
