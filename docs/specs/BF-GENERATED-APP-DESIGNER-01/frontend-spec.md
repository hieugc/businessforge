# Frontend Specification — BF-GENERATED-APP-DESIGNER-01

```mermaid
flowchart TD
    IR["Business IR (Entities, Features, Permissions)"] --> NAV["Navigation & Route Builder"]
    NAV --> PAGE["Page & Layout Builder (List / Detail / Form / Dashboard)"]
    PAGE --> BIND["Component & API Client Binding (OpenAPI 3.1)"]
    BIND --> SLOTS["extensionRegistry.ts Custom Slots"]
```
