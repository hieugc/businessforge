# Acceptance criteria and evidence requirements

## Global definition of done

A development task is DONE only when (1) source or config is committed; (2) focused tests run and pass;
(3) business and generated files are linked with stable IDs; (4) no custom code is overwritten;
(5) docs and source mappings match actual code; (6) task status and Git SHA are recorded.

## Milestones

- M1: Multi-domain schema → EF/.NET backend (CRM + Inventory + HRM); compile and test.
- M2: React CRUD pages use real APIs, compatible with backend types and auth.
- M3: Feature selection → execution graph → source spans; rule simulation/unit/integration/E2E.
- M4: isolated job + direct fast-forward push to main + remote SHA verified + runnable demo + MCP.

## Non-goals of the bootstrap

The starter ships an actual model generator proof, REST project index and basic React Studio.
It does NOT yet implement universal CRUD/DB/workflow generation, production GitHub App,
Business Rule Studio, source call graph, or actual project deployment.
These are tracked in tasks/tasks.json and must not be called complete until implemented.
