# Backend Technical Specification — {{TASK_ID}}

## 1. Runtime and architecture context
- Target .NET project(s): [TODO]
- Layer ownership: Domain / Application / Infrastructure / API
- Existing vertical slice to reuse: [TODO]
- Existing package/generator/template: [TODO]
- Architecture profile and version: [TODO]
- Business IR / manifest revision SHA: [TODO]

## 2. API contract
| Operation ID | Method | Route | Actor/capability | Request schema | Response schema | Error responses |
|---|---|---|---|---|---|---|
| [TODO] | | | | | | |

For every operation define authentication, trusted workspace resolution, server-side authorization, validation order, stable error codes, HTTP status, ProblemDetails, pagination, idempotency, ETag/xmin/If-Match, cancellation, and timeout semantics.

## 3. Typed interfaces and functions
| Interface | Owning project/namespace | Exact method signature | Caller | Implementation | DI lifetime | Contract |
|---|---|---|---|---|---|---|
| `IExamplePort` | [TODO] | `Task<Result> ExecuteAsync(Input input, CancellationToken ct)` | [TODO] | [TODO] | [TODO] | [TODO] |

For each method specify input/output/nullability, preconditions/postconditions, business rules, errors, transaction owner, side effects, retry/idempotency, cancellation, and observability fields.

## 4. Actual call graph
Replace this example with actual classes and method names. Do not approve generic nodes.

```mermaid
flowchart TD
    UI["React action / route"] --> API["ExampleController.PostAsync"]
    API --> AUTH["WorkspaceAuthorization.RequireAsync"]
    AUTH --> VALIDATE["ExampleValidator.ValidateAsync"]
    VALIDATE --> UC["ExampleUseCase.ExecuteAsync"]
    UC --> PORT["IExampleRepository.SaveAsync"]
    PORT --> ADAPTER["EfExampleRepository.SaveAsync"]
    ADAPTER --> DB["ExampleDbContext.SaveChangesAsync"]
    UC --> OUT["IOutboxWriter.AppendAsync"]
```

| Edge | Caller method | Callee method | Boundary rule | Test |
|---|---|---|---|---|
| E-01 | [TODO] | [TODO] | [TODO] | [TODO] |

## 5. Data model and database effects
| Entity/table | Field | Type/nullability | Key/index/FK | Before | After | Migration |
|---|---|---|---|---|---|---|
| [TODO] | | | | | | |

- EF configuration owner: [TODO]
- Migration candidate path: [TODO]
- Destructive operation: [NONE / exact operation]
- Upgrade and recovery test: [TODO]
- Never auto-apply destructive migrations.

## 6. Validation, authorization and transaction sequence
1. Resolve authenticated actor and workspace from trusted server context.
2. Load target record within authorized scope.
3. Check capability and business preconditions.
4. Validate command and concurrency token.
5. Begin/participate in declared transaction.
6. Apply business state transition.
7. Persist entity and required outbox/audit records atomically.
8. Commit and return the declared response.

Document any justified deviation.

## 7. Test-first specification
| Test ID | Type | Given | When | Expected result | Expected DB state | RED/GREEN evidence |
|---|---|---|---|---|---|---|
| BE-T01 | Unit | | | | | |
| BE-T02 | Integration | | | | | |
| BE-T03 | Authorization denied | | | | **Unchanged** | |
| BE-T04 | Validation rejected | | | | **Unchanged** | |
| BE-T05 | Concurrency/idempotency | | | | | |

Expected values derive from the approved business contract, not the implementation under test.

## 8. Tool plan
| Stage | Tool | Exact command/tool | Expected output | Gate |
|---|---|---|---|---|
| Discovery | git grep / bf-pipeline.sh discover | [TODO] | Symbol/call-site report | discovery |
| Package docs | Context7 / official docs | [TODO] | Version/API evidence | reuse |
| Contract compile | dotnet | [TODO] | Compiled interface | contractCompile |
| RED | xUnit / Testcontainers | [TODO] | Intended assertion fails | red |
| GREEN | dotnet test | [TODO] | Pass | green |
| Architecture | architecture-check.sh / analyzer | [TODO] | No boundary violation | architecture |
| Release | dotnet build -c Release | [TODO] | Build report | releaseBuild |

## 9. Generated/custom ownership
| Path/pattern | Owner | Generator/template | Hand-edit allowed? | Preservation test |
|---|---|---|---|---|
| [TODO] | Generated / Custom / Handwritten | | | |

## 10. Observability and security
- Log fields: [TODO]
- Secret/PII exclusions: [TODO]
- Rate limits/timeouts: [TODO]
- Audit events: [TODO]
- Threat/abuse cases: [TODO]

## 11. Non-goals and unresolved questions
- [TODO]
