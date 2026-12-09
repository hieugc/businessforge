# Architecture and Ownership Specification — BF-UI-CONTRAST-01

## Placement and verification
`src/BusinessForge.Studio/src/shared/design-system/tokens.css` là nguồn palette runtime; theme selectors trong shared/ui/theme.ts và CSS. Feature dùng semantic tokens trực tiếp hoặc qua Tailwind bridge. Rule/fixture trong quality/frontend hoặc Studio tests/shared-ui, browser E2E ngoài feature.

## Actual project graph
```mermaid
flowchart LR
    P["App + shared/ui/theme.ts: Light/Dark/System"] --> C["html data-theme + color-scheme"]
    T["tokens.css"] --> W["Semantic CSS / Tailwind bridge"]
    C --> W
    W --> L["Studio controls and surfaces"]
    L --> E["Playwright computed styles / keyboard"]
    T --> M["Token contrast checks"]
```

## Dependency matrix
Feature → shared token allowed; token không import feature; quality runner đọc CSS/fixtures; generated template palette tách riêng.

## Ownership
Handwritten design system: palette/semantic mapping. Handwritten feature: dùng cặp đã duyệt, không chép HEX cho interactive text. Test ownership: shared-ui + E2E; brand assets kiểm khi có text/controls.

## Impact graph
Token đổi có thể ảnh hưởng SignIn/Workbench/Dialogs/Graph/Generation; gate theme chạy trên cả hai scheme. Không đổi auth API, i18n key hay business manifest.

## Required checks
Token report, Studio lint/typecheck, browser fixture same SHA, static and computed colors; reject unresolved critical surface unless manual evidence signed; không chạy full backend cho chỉ CSS.
