# Catalog màn hình và hành trình

“Có điểm nối” nghĩa là tìm thấy component hoặc API trong repo. Bằng chứng nghiệm thu cần một lần chạy riêng. “Đề xuất” mô tả thiết kế đích. Sidebar có thể mở một vùng hoặc tab hiện có. Đặc tả dùng tên màn hình ổn định và giữ cách điều hướng nội bộ hiện hành. [Danh mục ST-UI-001–021](../../architecture/ui/05-studio-screen-specifications.md)

### 1. Đăng nhập · ST-UI-001

**Bố cục.** Desktop chia đôi. Bên trái đặt logo và hình minh họa sản phẩm trên nền xanh. Bên phải là form rộng tối đa 440 px gồm định danh, mật khẩu, nút hiện/ẩn và “Đăng nhập”. Mobile ưu tiên form, thu gọn phần minh họa. Chọn nhãn “Tên đăng nhập” theo hợp đồng hiện tại. Chỉ dùng nhãn Email khi backend hỗ trợ định danh bằng email.

**Luồng.** Enter gửi một lần, chờ xác nhận danh tính rồi mở workspace. 401 báo lỗi chung; 404 tại endpoint đăng nhập báo dịch vụ chưa sẵn sàng, cho thử lại. Giữ định danh sau lỗi và đưa focus về nơi có thể sửa. “Ghi nhớ tôi” và “Quên mật khẩu” trong ảnh là đề xuất chờ cơ chế phiên/khôi phục tương ứng. Mật khẩu và bearer token không đi vào preference hoặc URL. [Spec đăng nhập](../UIX-04/frontend-spec.md)

### 2. Shell và Tổng quan · Dashboard đề xuất

**Bố cục.** Sidebar cấp workspace gồm Tổng quan, Dự án, Templates và Factory. Business Workbench, Entity Designer, Graph/ERD và Generation Explorer chỉ xuất hiện trong [panel tiến trình theo Project](project-process-panel.md) sau khi mở một Project. Cuối menu đặt Settings và Users theo quyền. Thanh trên hiển thị trợ giúp, tài khoản và tìm kiếm có phạm vi. Dashboard có lời chào theo danh tính đã xác nhận, bốn thẻ số liệu, danh sách dự án gần đây và nhóm thao tác nhanh. Ở màn hẹp thứ tự là tiêu đề, hành động chính, số liệu, dự án, thao tác phụ.

**Dữ liệu.** Projects đếm dự án của workspace mà người dùng được đọc. Entities/Relationships cần tổng hợp từ revision đã lưu với phạm vi hiển thị rõ. Generated Apps cần số artifact ứng dụng đã xác minh theo quy tắc đếm thống nhất. Nếu chỉ có dữ liệu của một project, đặt tên project trên thẻ. Nếu thiếu nguồn tổng hợp, ẩn thẻ hoặc ghi “Chưa có số liệu”. Chỉ hiển thị xu hướng khi có kỳ so sánh. Nguồn thời gian thật quyết định thứ tự gần đây. Không suy thời điểm từ thứ tự trả về.

**Hành động.** “Xem tất cả” mở Projects, “Tạo dự án” mở form theo quyền. Workbench, ERD và Generate cần chọn dự án. Generate đưa tới bước kiểm tra revision trước khi gửi. Tìm kiếm toàn workspace, chuông thông báo và badge chưa đọc chờ hợp đồng tương ứng. Tìm trong danh sách hiện tại có thể hoạt động ngay với nhãn phạm vi chính xác.

### 3. Dự án và tạo dự án · ST-UI-002

**Có điểm nối.** Tiêu đề, ô tìm theo tên/mã, nút Tạo dự án, danh sách tên, mô tả hoặc domain, cập nhật, trạng thái và menu thao tác. Mỗi dòng có nút Mở. Tab All/Active/Draft/Archived chỉ xuất hiện khi nguồn dữ liệu có nghĩa trạng thái tương ứng. Danh sách rỗng của Viewer giải thích cần được cấp quyền hoặc thêm dự án; Editor được phép thấy CTA tạo. Không tự điền CRM, HRM hay Inventory khi database trống.

Form có tên, slug và mô tả. Kiểm tra theo hợp đồng hiện hành, giữ dữ liệu khi trùng slug (409), refresh danh sách sau 201. Chuyển workspace phải hủy request cũ và xóa hàng hiển thị thuộc workspace trước. [Catalog nguồn](../../../src/BusinessForge.Studio/src/features/projects/ProjectCatalogView.tsx) · [Form nguồn](../../../src/BusinessForge.Studio/src/features/projects/ProjectCreateForm.tsx)

### 4. Business Workbench · ST-UI-003, 007, 008, 013–017

**Màn chính.** Breadcrumb Dự án / tên dự án / Workbench. Header có trạng thái draft hoặc revision, Undo/Redo, Save và Generate theo quyền. Overview có thông tin project và danh sách capability. Cây bên trái tổ chức các mục theo Business Definition. Bên phải hiển thị thông tin mục được chọn. Tỷ lệ hoàn thiện chỉ có khi đã định nghĩa được mẫu số và điều kiện hoàn thành từng mục. Nếu chưa có, hiển thị số mục thực có.

| Vùng | Dữ liệu, thao tác chính | Kết quả và ngoại lệ |
| --- | --- | --- |
| Capabilities, Features & Rules | Chọn feature theo stable ID, xem rule và quyền, sửa draft bằng lệnh đã hỗ trợ. | Chưa có rule hiện trạng thái trống. Kiểu chưa được editor hỗ trợ có lối sang JSON cho người đủ quyền. |
| Processes, Requirements, Notes | Tabs trong ảnh là thiết kế đích. Chỉ cho ghi khi có schema, quyền và thao tác lưu tương ứng. | Phân biệt flow thực thi với vòng đời entity. Nội dung chưa có hợp đồng được đánh dấu chưa hỗ trợ. |
| Validation và rule tests | Chọn field/operation, kiểm sample, mở lỗi theo đường dẫn. Ca test lưu/chạy trên revision xác định. | Validate draft tách khỏi Save. Kết quả có input, expected, actual, revision và trạng thái đã chạy/chưa chạy. |
| JSON và so sánh | JSON editor giữ bản nhập sai để sửa. Khi save gặp 409, mở hai bản local/remote, có chọn nạp lại hoặc quay về draft. | Không tự ghi đè. Viewer xem read-only. Nguồn hiển thị dài cuộn trong panel. |
| Permission diff và review | Đối chiếu thay đổi grant theo revision; người có quyền gửi phê duyệt bản đã lưu. | Diff cục bộ và receipt phê duyệt có nhãn riêng. Chỉ cập nhật trạng thái sau phản hồi đúng digest. |

### 5. Entity Designer và Graph/ERD · ST-UI-004–006, 009–012

**Designer.** Panel trái có tìm kiếm, danh sách entity và nút thêm theo quyền. Chọn entity mở inspector với tab Thuộc tính, Quan hệ, Ràng buộc. Cột thuộc tính gồm tên, kiểu, required, khóa hoặc constraint khi được khai báo. Chọn hàng để sửa; field lỗi được liên kết với thông báo. Thêm/sửa chỉ đổi draft. Save đi qua Workbench. Mobile dùng danh sách → chi tiết → quay lại đúng entity đã chọn.

**ERD.** Canvas có tiêu đề project/revision, card mỗi entity, hàng cho PK/FK, đường nối có hướng và cardinality theo relationship. Tìm node, chọn node/edge để xem inspector, zoom, fit-to-view. Tùy chọn Export trong ảnh cần nguồn xuất và định dạng đã kiểm chứng. Với quan hệ thiếu đích, hiện chẩn đoán ngay tại edge và một dòng tương ứng trong danh sách. Đổi vị trí node chỉ đổi cách xem. Có bảng văn bản tương đương và form nối quan hệ bằng bàn phím. Chọn cùng một stable ID trong Designer hay ERD phải mở cùng đối tượng.

**Các phép chiếu liên quan.** Business Graph hiển thị node nghiệp vụ theo draft hoặc revision đã ghim. Impact mở danh sách phụ thuộc của node được chọn, ghi rõ phạm vi phân tích. Sequence hiển thị các bước đã bind theo thứ tự, có danh sách đánh số. Khi thiếu binding hiển thị “Chưa có dữ liệu thực thi”. Các view này dùng chung selection và phân biệt dữ liệu mô hình với kết quả chạy. [Hợp đồng đồ thị](../../contracts/code-visualization.md)

### 6. Sinh ứng dụng, template và Factory

| Đích và cơ sở | Bố cục và hành động | Bằng chứng, lỗi và điều kiện |
| --- | --- | --- |
| Generation / ST-UI-018 · có điểm nối | Từ revision đã lưu, hiển thị profile, digest rút gọn, CTA Sinh ứng dụng. Explorer có job/attempt, tiến trình, danh sách artifact, preview và tải ZIP được cấp quyền. | Chặn gửi trùng khi pending. Phân biệt job hoàn tất, build đạt, test chưa chạy và artifact đủ điều kiện tải. Dừng poll ở trạng thái cuối; hủy preview cũ khi đổi attempt. |
| Templates / ST-UI-019 · có điểm nối có điều kiện | List có tên, version/metadata thực có, mở chi tiết. Form tạo theo capability của service và workspace. | 403 là thiếu quyền; service chưa cấu hình hiện unavailable. Empty sau một lần list thành công. Import/apply/archive chỉ hiển thị khi có hợp đồng được duyệt. |
| Factory / ST-UI-020 · inventory có điểm nối | Danh mục view/factory với nhãn loại, tình trạng hỗ trợ và chi tiết descriptor. Nếu có ứng dụng được xuất, dẫn tới receipt từ Explorer. | Tách descriptor thử nghiệm với ứng dụng đã build/tải được. Chỉ “Mở ứng dụng” khi có đích runtime xác thực. Không suy URL từ project slug. |

### 7. Thiết lập, người dùng, trợ giúp và tài khoản

| Đích và cơ sở | Trường và thao tác | Biên quyền/trạng thái |
| --- | --- | --- |
| Settings · có hợp đồng project, shell thiết lập là thiết kế đích | Nhóm theo phạm vi. Cá nhân có VI/EN và Light/Dark/System. Thiết lập project đọc theo project chọn, hiển thị giá trị đã lưu, validate trước Save. | Preference chỉ lưu theo spec riêng. 403 trả về trạng thái chỉ đọc hoặc thông báo từ chối. Chỉ hiện cài đặt workspace khi có backend sở hữu. |
| Users · có API, màn hình là thiết kế đích | Admin xem danh sách workspace, tạo người dùng, đổi role và xác nhận thu hồi. Dialog ghi rõ đúng đối tượng và hệ quả; focus trở về dòng sau hủy. | Hủy không ghi dữ liệu; thiếu quyền không hiển thị thông tin người dùng. Sau thành công nạp lại danh sách. Chênh lệch 200/204 khi thu hồi đã ghi tại F-04. |
| Trợ giúp / ST-UI-021 | Mở Guide từ header, giữ project, tab và bản nháp. Dialog có mục lục, hướng dẫn chữ, hình 3D khi máy hỗ trợ và nút đóng. | Thiếu WebGL hoặc bật giảm chuyển động vẫn đọc được. Escape trả focus về nút trợ giúp. |
| Tài khoản | Menu hiển thị danh tính và workspace đã xác nhận, tùy chọn cá nhân và Đăng xuất. | Đăng xuất xóa dữ liệu phiên khỏi màn hình, xử lý draft chưa lưu theo quy ước và về Sign In. |

[Quyền và tài khoản F-04](../../contracts/workspace-authentication.md) · [Tùy chọn Studio](../BF-STUDIO-PREFS-01/README.md) · [Guide modal](../BF-GUIDE-MODAL-01/README.md)

### 8. Bề mặt ngoài Studio

**App được sinh.** Shell riêng, menu tài nguyên, list, detail, create/edit, thao tác theo capability, trạng thái empty/denied/conflict và extension slot. Mỗi app lấy bản ghi từ database riêng. Với project chỉ khai báo metadata, hiện tài nguyên và trạng thái chưa có thao tác khả dụng. Xác nhận dữ liệu bằng hai workspace hoặc scope độc lập và mở app đã giải nén. [Chi tiết GEN-UI-01–07](../../architecture/ui/06-generated-app-ui.md)

**Panel MCP.** Theo style và chiều rộng của host. Hiển thị descriptor project/revision, trạng thái chạy và diff có evidence. Generate, Review diff và Attach context chỉ khả dụng khi bridge và quyền tương ứng có thật. Dữ liệu sai shape hoặc mất kết nối giữ panel ở trạng thái giải thích được. UI host hiện là prototype. [Chi tiết MCP-UI-01](../../architecture/ui/07-mcp-app-ui.md)
