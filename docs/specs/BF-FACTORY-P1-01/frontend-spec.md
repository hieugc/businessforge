# Frontend Technical Specification — BF-FACTORY-P1-01

1. **Visual Workflow Designer**: Interactive node/edge canvas (drag-and-drop + keyboard editing) for Entity Lifecycle Workflow and Business Flow, synced with `ProjectWorkbench` IR validation.
2. **Generic Generated App UI**: Add `ModelGen/templates/frontend/` templates for summary dashboard KPIs, filterable/searchable tables, aggregate reporting views, and state-machine transition action panels driven by capabilities.
3. **Studio CSS Token Migration & Observability UI**: Replace remaining raw hex/px values in `style.css` with `--bf-*` tokens from `tokens.css`; add stage/attempt log timeline to `GenerationExplorer.tsx`.
