# Task specifications

Versioned specifications by task ID. Start from the [seven templates](../../config/agent-pipeline/templates/). A spec directory is not approval; claims and receipts belong to the [agent pipeline](../guides/agent-pipeline.md).

For product-wide work, use the [Application Factory master specification](BF-APPLICATION-FACTORY-01/README.md), its feature inventory and the remediation registry. Open a named narrow contract for implementation.

| Spec | Scope | Status |
| --- | --- | --- |
| [BF-UI-CONTRAST-01](BF-UI-CONTRAST-01/README.md) | Bảng màu và kiểm tương phản Sáng/Tối/System | Draft |
| [BF-FLOW-STUDIO-01](BF-FLOW-STUDIO-01/README.md) | Canvas kéo-thả và kiểm API theo thao tác | Draft |
| [BF-MCP-READ-01](BF-MCP-READ-01/README.md) | MCP stdio chỉ đọc và nghiệm thu qua host thật | Draft |
| [UIX-04](UIX-04/README.md) | Studio Sign In and Projects | Draft |
| [BF-STUDIO-UI-01](BF-STUDIO-UI-01/README.md) | [Support UI adoption](BF-STUDIO-UI-01/support-adoption.md), 48 surfaces, capability và nghiệm thu | Draft |
| [BF-STYLE-01](BF-STYLE-01/README.md) | Shared code style | Phase 1 C# approved; Phase 2 draft |
| [BF-FACTORY-CRM](BF-FACTORY-CRM/README.md) | CRM from Studio to standalone acceptance | Draft |
| [BF-FACTORY-HRM](BF-FACTORY-HRM/README.md) | HRM from Studio to standalone acceptance | Draft |
| [BF-FACTORY-INVENTORY](BF-FACTORY-INVENTORY/README.md) | Inventory from Studio to standalone acceptance | Draft |
| [BF-THEME-01](BF-THEME-01/README.md) | Versioned presentation tokens | Draft |
| [BF-API-RESPONSE-01](BF-API-RESPONSE-01/README.md) | Chuẩn hóa phản hồi API, bắt đầu từ đăng nhập Studio | Draft |
| [BF-STUDIO-PREFS-01](BF-STUDIO-PREFS-01/README.md) | Studio VI/EN và Light/Dark/System | Draft |

See the [Studio reference review](studio-reference-review.md) and [shared factory evidence protocol](factory-acceptance.md) for all three packages.

Find a bundle with `bash scripts/bf-pipeline.sh triage --spec SPEC-ID`. Lookup checks template structure only.

Đối chiếu inventory tính năng và baseline: [BusinessForge capability reconciliation](businessforge-capability-reconciliation.md).
