# UI Component Libraries Inventory (`.references/ui-libraries/`)

Tài liệu thống kê chính xác các kho component đã tải về tại `.references/ui-libraries/` thông qua `bash scripts/bootstrap/clone-references.sh --ui-libraries` (chỉ dùng để tham chiếu và trích xuất template, không đưa vào Git hoặc biên dịch trực tiếp thành dependency).

## Tổng hợp số lượng thực tế trên đĩa

| STT | Kho Component | Origin | Pinned Commit SHA | License | Số lượng kiểm đếm trên đĩa |
| ---: | --- | --- | --- | --- | --- |
| 1 | **shadcn/ui** | `https://github.com/shadcn-ui/ui.git` | `b37b8de86abf8da35698ac8a0249118959330ed6` | MIT | **61** UI primitives + **28** block modules (**102** block `.tsx`) |
| 2 | **Blocks.so** | `https://github.com/ephraimduncan/blocks.git` | `5ff826f2d91b286a16b2687f016d383cdd9c3e46` | MIT | **107** block `.tsx` (`content/components`) + **57** app UI `.tsx` (`src/components`) |
| 3 | **Untitled UI React** | `https://github.com/untitleduico/react.git` | `bff7606f3ce705f0ba5984f383f11f865024e1f7` | MIT | **297** component `.tsx` (`src/components` / `components`) |
| 4 | **Tremor** | `https://github.com/tremorlabs/tremor.git` | `ca4d588f47820ff3d514d37fa4ee08a4222dec11` | Apache-2.0 | **84** dashboard/KPI/chart `.tsx` (`src/components`) |
| 5 | **Coss UI** | `https://github.com/cosscom/ui.git` | `30e2d2bc4fdfa71087dd9d14cb309323023e7fd2` | MIT | **708** registry/package `.tsx` (`apps/ui/registry`, `packages`) |
| 6 | **Shadcn Admin** | `https://github.com/satnaing/shadcn-admin.git` | `de00d9aecf83d50a2aba9770fdf25c4811b39281` | MIT | **136** feature & UI `.tsx` (`src/features`, `src/components`) |
| 7 | **Refine** | `https://github.com/refinedev/refine.git` | `2352eb5b6539e2f39ad9aef652279ad1dcf2c467` | MIT | **38** packages + **269** UI adapter `.tsx` (`antd`, `mui`, `mantine`, `chakra-ui`) |

**Tổng cộng:** **1,721** file `.tsx` component / block / UI adapter trên cả 7 kho.

## Lệnh cập nhật lại

```bash
bash scripts/bootstrap/clone-references.sh --ui-libraries
```

Danh sách commit SHA được lưu tự động tại `.businessforge/reference-lock.tsv`.
