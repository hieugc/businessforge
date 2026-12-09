# Architecture and Ownership Specification — BF-STUDIO-PREFS-01

## Placement and verification
App composition giữ một PreferencesProvider. Logic format/message ở shared, theme tokens ở shared/design-system với selector data-theme. Không tạo collection thư mục trống hay import chéo nội bộ feature.

## Actual project graph
```mermaid
flowchart LR
    B["app/bootstrap/main.tsx"] --> A["app/App.tsx"]
    A --> P["Shared preferences provider (proposed)"]
    P --> W["Browser: localStorage and matchMedia"]
    A --> S["features/auth/SignIn"]
    A --> D["app/shell/WorkspaceDashboard"]
    S --> P
    D --> P
```

## Dependency matrix
App → shared/feature, feature → shared, shared không → feature/app. Gate frontend-lint và shared-ui/auth.

## Ownership
Path đề xuất: shared/preferences cho logic sở thích và catalog khóa loại; shared/design-system/tokens.css cho palette; app/App.tsx, app/shell/, features/auth/SignIn.tsx cho wiring và bố cục. Không sửa generated output/API.

## Impact graph
PreferencesProvider → html lang/data-theme và browser storage; SignIn và WorkspaceDashboard dùng translator và selector, không gọi API để lưu lựa chọn.

## Required checks
Staged paths đúng scope, typecheck, key parity, không có API/DB diff, test light/dark/system và VI/EN.
