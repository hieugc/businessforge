# CRM Lead CRUD: hợp đồng mock BE-02

Dùng [OpenAPI 3.1](crm-lead-crud.openapi.json) và các ví dụ trong từng operation
để viết mock FE/CLI trước. **Đây là draft cho tích hợp**, không cấp quyền hay bật
route thật. Nguồn kiểu dữ liệu là [CRM manifest](../../business/projects/crm.json);
spec ghi SHA-256 của manifest. Kiểm lại bằng
`dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --filter FullyQualifiedName~CrmLeadCrudContract`.
Lệnh này kiểm hợp đồng OpenAPI, không thay smoke PostgreSQL.

| Operation | Route [workspace] | Kết quả |
| --- | --- | --- |
| `crm_leads_list` | GET `/api/leads?page=1&pageSize=25` | 200, `items/total/page/pageSize/canCreate`, sắp ổn định theo UUID |
| `crm_leads_detail` | GET `/api/leads/{leadId}` | 200 + `ETag`, hoặc 404 |
| `crm_leads_create` | POST `/api/leads` | 201 + `Location` + `ETag` |
| `crm_leads_update` | PUT `/api/leads/{leadId}` | 200 + ETag mới; 428 thiếu `If-Match`, 412 nếu stale |
| `crm_leads_delete` | DELETE `/api/leads/{leadId}` | 204 không body; 409 LEAD_HAS_CONTACTS, không cascade; cùng kiểm ETag |

- Body create/update: `{"name":"An Nguyen","source":"Website","amount":1250.50}`.
  `id` do server sinh; `status` và `ownerId` chỉ đọc trong CRUD. Chuyển
  trạng thái/gán owner dùng workflow/action riêng. Rule `LEAD_AMOUNT_MIN`
  hiện thuộc AssignLead, không tự áp thành rule CRUD.
- Lấy ETag từ response và gửi nguyên giá trị trong `If-Match` khi sửa/xóa.
  Không dùng UUID hay timestamp làm phiên bản; không tự retry khi nhận 412.
- Role đề xuất để mock: Viewer đọc, Editor ghi. Bearer bắt buộc; 401 chưa
  đăng nhập, 403 thiếu quyền hoặc sai workspace. Không gửi workspace ID
  trong body. Manifest hiện chưa cấp các quyền CRUD mới.
- Nghiệm thu backend: CRUD fixture trên PostgreSQL, đúng workspace, hai PUT
  cùng version chỉ một thắng, DELETE không được cascade Contact.


## Xác minh trên fixture có quyền khai báo

Probe trong [bằng chứng lịch sử](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/crm-lead-crud.md) từng chạy qua
entrypoint ASP.NET, xác minh create/list/detail/update/delete trên PostgreSQL 17
tạm. List có thứ tự UUID ổn định ở hai trang; workspace khác bị từ chối. Hai
PUT dùng cùng ETag chỉ một lượt thắng, dùng `xmin` cho CAS; DELETE mắc Contact
trả 409 và không làm mất liên kết. Body thêm owner không hợp lệ.

CRM chính chưa có bốn feature ghi/đọc mới nên generator vẫn không bật chúng.
Khi một manifest chỉ khai báo một phần hoặc thiếu quyền, generator từ chối
thay vì tự suy ra quyền ghi. Chưa áp migration hay sửa DB chính.
