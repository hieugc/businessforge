# Task Contract — BF-FACTORY-P2-01

## 1. Metadata
- Title: P2 Multi-Profile, Plugin Ecosystem, Multi-Agent/Model Acceptance, Self-Hosted Factory & Domain Expansion
- Kind: fullstack
- Owner: unassigned
- Source task: Master Feature Audit §16.3, §18, §19, §21 (P2)
- Approved Business Definition revision/SHA: `11a11b9`
- Contract revision/SHA: `PROPOSED`

Status: DRAFT

- Shared context index: [agent-context](../../guides/agent-context.md)
- Canonical manifest and current acceptance evidence: [engine-blueprint](../../architecture/engine-blueprint.md), [factory-acceptance](../factory-acceptance.md)

## 2. Business outcome
Scale BusinessForge into a multi-architecture, extensible, self-hosting Application Factory verified across multiple models, specialized contract-bound AI agents, and full enterprise domains (`HRM`, `Inventory`, `ERP`, `E-commerce`, `CAD`).

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Platform Architect | Register architecture profiles and extension plugins | Bypass capability/license policy | Repository-governed |
| AI Agent Roles (BA/Arch/BE/FE/QA/Sec/Docs) | Author contracts, generate code, run verification via approved MCP/pipeline gates | Bypass `Status: APPROVED` or mutate business rules autonomously | Contract-bound |
| Domain User | Run HRM leave approval, Inventory adjustments/reservations, ERP/E-commerce/CAD workflows | Cross-workspace access | Generated app + Studio |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| FAC-P2-01 | Select non-default profile | Validated `ArchitectureProfile` (`> modular-monolith-clean-ddd-vslice@1.0.0`) | `GenerationPlanCompiler` selects compatible adapters and verifies end-to-end build | PROF-01 | Architect |
| FAC-P2-02 | Register generator plugin | Versioned plugin manifest & sandboxed adapter contract | Extends emitters/templates without modifying Engine core | EXT-01..03 | Architect |
| FAC-P2-03 | Multi-agent & Multi-model run | Same canonical manifest + independent test suite | Multiple models/agents pass identical contract tests with deterministic output | ACC-M01 | CI / QA |
| FAC-P2-04 | Self-hosted Factory runtime | `business/internal/*.json` (14 internal views) | ControlApi + Studio run self-generated management slices with real persistence | SELF-01 | Admin |
| FAC-P2-05 | Domain expansion | Complete manifests for `hrm.json` (leave approval), `inventory.json` (stock adjust/reserve), `erp.json`, `ecommerce.json`, `cad.json` | Full CRUD + workflow + permission + E2E tests pass per domain | DOM-01..05 | Editor+ |

## 5. Invariants and data effects
- Stable IDs to preserve: Profile ID/version, Plugin ID/version, Internal view IDs (14), Domain entity/feature IDs
- Data created/updated/deleted: Profile/Plugin registry entries; domain test databases strictly isolated
- Transaction boundary: Clean-room isolation per domain & model run
- Idempotency/concurrency behavior: Multi-agent path reservations prevent overlapping edits
- Rejected/denied request leaves DB unchanged: YES
- Audit/event side effects: Cross-model acceptance matrix + plugin compatibility digest

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Incompatible plugin / profile | Version mismatch or missing capability | `StarterAdapterRegistry` / `ProfileResolver` rejects | Unchanged | Pin compatible version |
| Model divergence | Model B fails acceptance suite passed by Model A | Marked `Failed` in multi-model matrix; blocks promotion | Unchanged | Fix prompt/contract |

## 7. Scope and non-goals
- In scope: Multi-profile generation, Plugin ecosystem, Multi-agent/Multi-model runtime acceptance, Self-hosted 14 internal views, HRM/Inventory feature completion, ERP/E-commerce/CAD manifests
- Explicitly out of scope: Replacing P0/P1 core gates (`BF-FACTORY-P0-01`, `BF-FACTORY-P1-01` must be completed first)

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| P2-AC01 | 2+ architecture profiles + 1 external plugin | Generate & build starter | Clean-room build + architecture conformance pass without core edits | P2-T01 | `Engine.Tests` |
| P2-AC02 | 2 independent AI models | Execute same contract suite | Both achieve 100% deterministic pass without weakening assertions | P2-T02 | Acceptance matrix |
| P2-AC03 | Complete HRM & Inventory + ERP/E-commerce/CAD manifests | Run `R0–R5` clean-room acceptance | CRUD, workflows, DB constraints, and browser E2E pass | P2-T03 | Clean-room matrix |

## 9. Approved assumptions and open questions
- Approved assumptions: Requires `BF-FACTORY-P0-01` and `BF-FACTORY-P1-01` gates as foundation.
- Blocking questions: License review required for any external plugin packages; target architecture for second profile (e.g. Vertical Slice / Microservice).
- Behavior changes requiring approval: Each new domain manifest (`erp.json`, `ecommerce.json`, `cad.json`) and plugin ABI contract.

## 10. Traceability
`Master Audit §16.3, §18, §19, §21 (P2)` → `FAC-P2-01..05` → `P2-T01..T03`
