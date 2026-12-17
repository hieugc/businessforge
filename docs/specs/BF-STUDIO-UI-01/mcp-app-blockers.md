# Nhóm F · Blockers và môi trường cần cấp cho `MCP-01` và `APP-01`

Không viết SPEC backend cho nhóm này theo phạm vi đã chốt; chỉ ghi nhận blocker và điều kiện môi trường cần cấp.

## 1. `MCP-01` · MCP Host Panel (`/mcp/host` · `McpHostScreen`)
- **Trạng thái hiện tại**: `NotRun / BLOCKED` · `Absence PASS` ([mapping](support-adoption-mapping.md#surfaces-bổ-sung--5)).
- **Blocker kỹ thuật**:
  - `BF-MCP-READ-01` ([README](../BF-MCP-READ-01/README.md)) chạy qua **MCP stdio** trên host cục bộ; BusinessForge Studio chạy trên trình duyệt, hiện **không có HTTP/SSE bridge** được xác thực JWT + `workspace_id` để giao tiếp với MCP host.
  - Kiểm tra bổ trợ giao thức (`FactoryMcpTransportTests`, `CliAndMcpTests`) thuộc `BusinessForge.Engine.Tests`, tách biệt với Studio UI ([verification](support-adoption-verification.md#ac-mcp-01)).
- **Môi trường / quyết định cần cấp**:
  - Xác định có cần mở Studio HTTP MCP bridge hay giữ MCP chỉ ở mức CLI/stdio local. Nếu mở, cần duyệt riêng boundary bảo mật (auth, workspace scope, allowlist tool read-only) trước khi viết SPEC.

## 2. `APP-01` · Standalone App (`/standalone/invoiceflow` · `StandaloneAppScreen`)
- **Trạng thái hiện tại**: `NotRun / PASS (standalone clean-room)` ([mapping](support-adoption-mapping.md#surfaces-bổ-sung--5)).
- **Blocker kỹ thuật**:
  - Luồng backend + DB clean-room đã có đường kiểm (`tests/E2E/p0-customer-management-e2e.cjs` theo [factory-acceptance.md](../factory-acceptance.md)), nhưng phần **giao diện visual của APP-01** trong `BF-STUDIO-UI-01` đang `NotRun` vì `StandaloneApp` là ứng dụng sinh ra độc lập (extract ZIP từ `GenerationExplorer`, tự build và chạy API + PostgreSQL + React frontend riêng, không nằm trong Studio shell).
- **Môi trường cần cấp để chạy phần visual `NotRun`**:
  - Môi trường clean-room cô lập có đủ: PostgreSQL instance riêng cho generated app, .NET 10 SDK (`~/.dotnet`), Node 22 + pnpm store cho generated frontend, và cổng HTTP tách biệt với ControlApi/Studio để Playwright chạy kiểm `1440x900` và `390x844` kèm a11y trên app vừa giải nén từ ZIP.
