# Reuse Decision — BF-MCP-READ-01

Decision: EXTEND

## Search evidence
- `src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs` có stdio placeholder; không tái sử dụng phần framing/dispatch.
- `tools/BusinessForge.Mcp/FactoryTools.cs` có `DescribeProjectAsync`, `McpSessionContext`, `McpProjectDescriptor`. Tách đường đọc khỏi constructor còn phụ thuộc generation.
- `ProjectRegistry` và `ProjectRevisionStore` đã biết workspace; dùng lại nguồn và semantics Studio, không thêm catalog riêng.

## Decision rationale
Ưu tiên [C# SDK chính thức](https://github.com/modelcontextprotocol/csharp-sdk) cho hosting stdio, handshake, cancellation và schema/serialization. Chưa pin version hay approve dependency. Khi triển khai, xác minh SDK tương thích .NET 10 và target protocol bằng fixture, license transitive theo `config/dependencies/dependency-policy.json`, khai báo exact version ở CPM và cập nhật NuGet lockfile. Không tự viết thêm JSON-RPC loop nếu SDK đáp ứng; không dùng app prototype của MCP host để kết luận server đã hoạt động.

## If creating a reusable tool/template
Host đã có project `tools/BusinessForge.Mcp`; mở rộng project này thành executable chỉ đọc. Không tạo thêm executable cạnh tranh hoặc một template mới. Giữ hành vi Engine CLI ngoài `mcp`; chuyển lệnh stdio cũ sang thông báo thay thế ở stderr và exit nonzero, không quảng bá placeholder.
