# Independent Test Specification — BF-COMPONENT-CATALOG-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| CC-T01 | Unit | Studio vs Generated registry | Validate isolation | Zero Studio imports in Generated templates | `bash scripts/quality/frontend-lint.sh` |
| CC-T02 | Unit | Component descriptors | Duplicate ID check | Rejects duplicate IDs and unapproved licenses | `node --test tests/shared-ui/shared-ui.test.mjs` |
