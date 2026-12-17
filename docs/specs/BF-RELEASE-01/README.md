# BF-RELEASE-01 · Product Release & Promotion Console (`ST-21`)

**DRAFT.** Thiết kế màn hình Releases (`ST-21`) cho BusinessForge Studio, tách bạch **Task Release** (`AW-02`/`AW-04`), **ZIP Artifact** (`ST-20`), và **Product Release / Publish** (`ST-21`).

- [Task contract](task-contract.md)
- [Reuse decision](reuse-decision.md)
- [Architecture and ownership](architecture-spec.md)
- [Interfaces and call graph](interface-contract.md)
- [Backend and API matrix](backend-spec.md)
- [Frontend and UX states](frontend-spec.md)
- [Tests and acceptance](test-spec.md)

## Phân chia unit kiểm chứng
- **Unit D1 (Backend Release Registry & Publish Gate)**: Bổ sung `GET /api/projects/{projectId}/releases`, `POST /api/projects/{projectId}/releases` (tạo release candidate gắn `jobId` + `revisionId` + `artifactId` + `qualityEvidenceSha`), `POST /api/projects/{projectId}/releases/{releaseId}/publish` (Admin, gọi `IMainPublisherPort` / `RemoteReceiptVerifier`, fail-closed nếu thiếu binding/evidence/permit).
- **Unit D2 (Studio `ST-21` Releases View)**: Gắn tab/section Releases hiển thị riêng 3 khái niệm: Task Release status (read-only link), Generation ZIP receipt, và Product Release promotion/publish history.
