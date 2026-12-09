# Independent Test Specification — BF-CLEANROOM-ACCEPTANCE-01

| Test ID | Domain | Condition | Expected Evidence | Readiness Stage |
|---|---|---|---|---|
| CR-T01 | `crm` | Extracted ZIP in isolated dir + disposable PG | Lead CRUD, AssignLead, `401/403`, custom bytes preserved | `CleanRoomPassed` |
| CR-T02 | `hrm` | Extracted ZIP with leave-approval rules | Build, unit, DB FK/unique, browser flow | `CleanRoomPassed` (currently `Blocked` on missing rules) |
| CR-T03 | `inventory` | Extracted ZIP with SKU uniqueness & stock rules | Build, unit, DB unique violation `409`, browser flow | `CleanRoomPassed` (currently `Blocked` on missing rules) |
| CR-T04 | Custom Canaries | Mutate custom extension slot, regenerate ZIP | Exact SHA-256 of custom file preserved | `ZIPVerified` |
