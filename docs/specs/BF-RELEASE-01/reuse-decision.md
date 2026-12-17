# Reuse Decision — BF-RELEASE-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Existing implementation | `git grep -n` | `MainPublisher` | `src/BusinessForge.ControlApi/GitHub/MainPublisher.cs:7-178` | Verified in source |
| Existing implementation | `git grep -n` | `generation-jobs` | `src/BusinessForge.ControlApi/Endpoints/GenerationEndpoints.cs:32-144` | Verified in source |
| Existing implementation | `git grep -n` | `"release"` | `src/BusinessForge.ControlApi/Endpoints/AgentWorkbenchEndpoints.cs:171,192` | Verified in source |
| Support prototype | `git grep -n` | `ReleaseAcceptanceScreen` | `references/support_businessforge/src/features/generation/GenerationScreens.tsx:463` | Verified in Support `@aa317213` |

## Decision rationale
- Chosen capability: Tái dùng `IMainPublisherPort` (`MainPublisher.cs`), `RemoteReceiptVerifier.cs`, `IRepositoryBindingPort`, và `GenerationEndpoints` artifact/job receipts.
- Why it satisfies contract: `MainPublisher` đã implement kiểm tra lease, commit receipt, quality evidence SHA, và fast-forward push; chỉ cần bọc bằng `ReleaseEndpoints` và lưu metadata vào PostgreSQL.
- Rejected alternatives: Dùng nút Task `Release` trong `ImplementationFactoryPanel` để thay thế Product Release (sai ngữ nghĩa: Task Release là vòng đời task agent, không phải phát hành ứng dụng sinh ra).
- License and maintenance: Stack .NET 10 + EF Core + React hiện có.
- Version/pinning: `.NET 10.0.404`, `src/BusinessForge.Studio/pnpm-lock.yaml`.

## If creating a reusable tool/template
- Stable ID and version: Không tạo template mới.
- Typed input schema: `CreateReleaseRequest`, `PublishReleaseRequest` (`PROPOSED`).
- Output manifest and ownership: `BusinessForge.ControlApi` + `BusinessForge.Studio`.
- Extension points: `IMainPublisherPort` giữ nguyên signature.
- Supported profiles: ControlApi + Studio.
- Fixtures and deterministic test: Bare Git repo cục bộ + PostgreSQL container.
- Existing consumers and migration plan: `GenerationExplorer` giữ nguyên artifact download/preview.
