# Frontend Technical Specification — BF-FACTORY-P0-01

1. **`FE-04` (Generated workflow & role-filtered nav)**: Update `ModelGen/templates/frontend/` (`PermissionActions.tsx`, `ResourceScreens.tsx`) so navigation and workflow action buttons render strictly from declared capabilities and user role grants.
2. **`V-04` (Interactive Graph/ERD/Sequence)**: Provide keyboard-accessible node/edge selection and layout persistence across tabs in `features/graph/`.
3. **`V-05` (Click-to-Source)**: Connect `features/graph/` node selection to authenticated ControlApi Git blob preview at pinned `commitSha`.
