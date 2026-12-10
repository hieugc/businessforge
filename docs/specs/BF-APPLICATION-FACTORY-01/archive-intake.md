# BF-FACTORY-ZIP-INTAKE-01 · Nhận source ZIP đã pin

Lát cắt P0 của [CR-LIB-02](../BF-CLEANROOM-ACCEPTANCE-01/acceptance-handoff.md), thuộc mục tiêu nhận source ZIP của Application Factory. Không mở lại C-06. CLI này dùng metadata hash/size mà người vận hành đã lấy từ job artifact đúng project/revision, sau khi xác minh provenance theo runbook. Công cụ chỉ kiểm và xuất file, không chạy file trong ZIP.

| Mục | Quyết định |
|---|---|
| Candidate | Base `ce2a0ca8842a4ba6ea18c660e3682796853b158c`, chọn path sạch trong shared main |
| Entry | `BusinessForge.Engine cleanroom-extract <archive> <expectedSha256> <expectedSizeBytes> <newOutputDir>` |
| Core | `Extract(string archivePath, string expectedSha256, long expectedSizeBytes, string outputPath)` nhận file local và identity. Return typed stage receipt gồm SHA, archive bytes, expanded bytes, file count. CLI exit nonzero trên dữ liệu/path lỗi. |
| Ownership | `EngineEntryPoint` → `Quality.CleanRoomArchive` → .NET file/ZIP/SHA primitives. Không thêm dependency hoặc sửa worker, API, schema, artifact format. Destination leaf phải chưa tồn tại, caller cấp parent có sẵn đáng tin cậy, ngoài checkout. |
| Dependency-first | Reuse `System.IO.Compression.ZipArchive`, SHA256, FileStream và same-parent directory rename. Worker archive producer kiểm inventory và giới hạn 10.000 files/128 MiB. Intake nhận single-disk ZIP dạng worker xuất, giới hạn thêm 256 MiB ZIP, 16 MiB central directory, 1.024 byte/path, 32 segments và 40.000 unique paths kể cả thư mục ngầm. Kiểm header count và bytes trước khi materialize qua thư viện. [ZIP format](https://support.pkware.com/pkzip/appnote) |
| Alternate | Preflight rồi để shell mở lại archive tạo khoảng trống giữa verify và extract. Chọn snapshot giới hạn trong thư mục staging riêng, kiểm hash, parse và extract từ snapshot duy nhất. |
| Existing shell | `scripts/quality/cleanroom-accept.sh` đang có thay đổi local và nhận contract một tham số. Lát cắt này dùng entry CLI rõ ràng. Wiring trusted metadata vào runner canonical cần task tiếp theo. |

## AC và test độc lập

| ID | Given / When | Then |
|---|---|---|
| ZI-01 | ZIP source tổng hợp đúng bytes và metadata; thư mục đích chưa có | Tái tạo file tree, kèm receipt hash/size/count và số bytes đã giải nén. |
| ZI-02 | Hash sai, size sai hoặc vượt giới hạn | Exit nonzero. Destination chưa xuất hiện. |
| ZI-03 | ZIP có path trùng/case alias, traversal, đặc biệt, symlink hoặc file-directory conflict | Exit nonzero, không publish tree, không ghi ra ngoài staging. |
| ZI-04 | Destination có dữ liệu hoặc entry list/expanded bytes vượt giới hạn | Exit nonzero, dữ liệu đích hiện có giữ nguyên. |
| ZI-05 | Một phần extraction lỗi, archive rỗng hoặc không đọc được | Dừng với lỗi, không publish tree hoặc receipt stage thành công. |

Chạy `dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --no-restore -nodeReuse:false --filter FullyQualifiedName~CleanRoomArchiveTests`, CLI smoke cùng fixture và architecture/devops check. Dùng [test specification](../BF-CLEANROOM-ACCEPTANCE-01/test-spec.md) cho DB, API, E2E và Custom preservation về sau. Status `ZipExtracted` chỉ chứng minh identity và extraction.
