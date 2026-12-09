# Independent Test Specification — BF-FACTORY-P2-01

## Source of expected behavior
- Approved Business Definition revision/SHA: `11a11b9`
- UC IDs: `FAC-P2-01..05`

## Test matrix
| ID | Layer | Scenario | Given | When | Expected result | Expected persisted state |
|---|---|---|---|---|---|---|
| P2-T01 | Engine | Multi-profile & plugin load | 2 profiles + sample plugin | Generate & build starter | Both profiles pass architecture conformance & tests | N/A |
| P2-T02 | Cross-Model | Multi-model acceptance | Same manifest + test suite executed by 2 models | Compare test receipts | Both achieve 100% pass deterministically | N/A |
| P2-T03 | Clean-room E2E | HRM/Inventory + ERP/Ecommerce/CAD | Complete manifests | Run `R0–R5` | All domain CRUD & workflow rules pass in isolated DB + browser | Isolated DB rows |

## RED proof
- HRM leave approval, Inventory adjustment/reservation, ERP/Ecommerce/CAD manifests, plugin ABI, and second profile do not exist yet.

## GREEN proof
- Full `R0–R5` acceptance matrix and cross-model test suite pass.
