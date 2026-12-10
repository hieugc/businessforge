# BF-FLOW-STUDIO-01 · Canvas kéo-thả và nghiệm thu API

**DRAFT.** Canvas kiểu n8n cho Business Flow của Studio, không sao chép runtime/integration của n8n. Tách nghiệm thu API đang có khỏi các API còn đề xuất.

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and canvas interaction](frontend-spec.md)
- [Xem graph tĩnh và mở editor fullscreen](graph-editor-ux.md)
- [Tests and evidence](test-spec.md)

## Phụ lục kỹ thuật
- [Sơ đồ khối: canvas, If/Else, Switch và luồng API](canvas-diagrams.md)
- [While/Do While và toán tử có kiểu](operators-and-loops.md)
- [Từ tạo project đến tải gói độc lập](packaging-journey.md)
- [Kho component và hợp đồng frontend ↔ backend](component-kit.md)

Pha B giữ phạm vi Start/End/If/Switch hiện có. Pha C ghi rõ yêu cầu toán tử/vòng lặp nhưng không khai báo đã chạy. Quy trình đóng gói và kho component cần phê duyệt từng phạm vi trước khi implement.
