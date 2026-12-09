# Backend Technical Specification — BF-FACTORY-P2-01

1. **Multi-profile Generation**: Support and verify at least one additional architecture profile alongside `modular-monolith-clean-ddd-vslice@1.0.0`.
2. **Plugin/Extension Ecosystem**: Define versioned plugin ABI (`id`, `version`, `capabilities`, `ownedPaths`) loaded via `StarterAdapterRegistry` without modifying Engine core.
3. **Self-hosted & Domain Manifests**: Implement backend APIs and workflow actions for `hrm.json` (leave approval), `inventory.json` (stock adjustment & reservation), the 14 `business/internal` views, and starter manifests for `erp.json`, `ecommerce.json`, `cad.json`.
