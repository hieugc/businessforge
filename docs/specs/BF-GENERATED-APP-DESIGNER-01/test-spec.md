# Independent Test Specification — BF-GENERATED-APP-DESIGNER-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| GAD-T01 | Unit | Entity with `List` only, no `Create` | Generate routes & screens | No Create button or route emitted | `bash scripts/quality/studio-tests.sh generated-app` |
| GAD-T02 | Unit | Custom extension slot `crm.leads.summary` | Regenerate app | Custom component bytes preserved | `bash scripts/quality/studio-tests.sh generated-app` |
