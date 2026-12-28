# Hướng dẫn cho Claude Code

- Dự án: Quản lý chung cư (nhiều dự án/toà) — .NET 11 modular monolith (Blazor Server + MudBlazor 9 cho BQL, Minimal API cho app cư dân), PostgreSQL 19, app Flutter cư dân trong `mobile/resident_app`.
- Ngôn ngữ giao diện & thông báo lỗi: tiếng Việt (gốc) + tiếng Anh. Chủ dự án là PM, không chuyên code: giải thích thay đổi ngắn gọn bằng tiếng Việt.
- Song ngữ: chữ giao diện viết tiếng Việt trong `T("...")` (hoặc truyền qua component tự dịch: `PageTitle2`, `StatusChip`, `Empty`, `GridCol Title`, snackbar của `AppPage.Run`); bản tiếng Anh thêm vào `src/ApartmentManager.Web/Localization/en.json` (khoá = câu tiếng Việt, câu có số liệu dùng `{0}`). Test `LocalizationTests` báo thiếu bản dịch. Dữ liệu người dùng nhập không dịch. API `/api` chọn ngôn ngữ theo header `Accept-Language` (web chỉ theo cookie); app Flutter dịch bằng `tr('...')` + bảng `_en` trong `mobile/resident_app/lib/i18n.dart`.
- Trợ giúp: `src/ApartmentManager.Web/Help/{vi,en}/*.md`, mỗi mục là tiêu đề `## Tên {#ma-muc}`; mã mục màn hình suy từ đường dẫn (`/billing/invoices` → `billing-invoices`, trang chi tiết thêm `-detail`). Thêm màn hình mới thì thêm mục ở cả hai ngôn ngữ (test `HelpTests` báo thiếu).
- Build: `dotnet build ApartmentManager.slnx`; test: `dotnet test --project tests/ApartmentManager.Tests` (biến `APARTMENT_TEST_DB` trỏ PostgreSQL; không có thì test tích hợp tự bỏ qua).
- Đa dự án: nhân viên chọn dự án (claim `proj`), mọi service nghiệp vụ gọi `me.RequireProject()`; cư dân (claim `kind=resident`) chỉ truy cập căn hộ của mình qua `IResidentAccess`.
- Vùng dữ liệu theo toà (claim `bld`, `ICurrentUser.BuildingScope`): danh sách dữ liệu gắn căn hộ phải lọc qua `DataScope` (`InScope` / `InBuildings`), mở chi tiết / thao tác theo Id gọi `db.EnsureApartmentAsync(me, apartmentId)`; thao tác toàn dự án gọi `me.RequireAllBuildings()`.
- Báo cáo: view dữ liệu ở `ReportViewsSql` (hằng `...V1` đã dùng trong migration — không sửa; đổi view thì thêm `ViewsV2` + migration mới). Báo cáo chuẩn thêm vào `StandardReports.All` (SQL trên `report.*`, cột đặt tên tiếng Việt bằng AS "..."). Mọi câu lệnh chạy qua `ReportEngine` (tài khoản chỉ đọc), không chạy SQL báo cáo bằng kết nối chính.
- Quyền mới: thêm vào `Permissions.All`; nếu tách từ quyền cũ thì khai báo trong `Permissions.SplitFrom` để vai trò hiện có được cấp tự động khi nâng cấp.
- Phân hệ không tham chiếu lẫn nhau; giao tiếp qua `SharedKernel` (`IBillableSource` đưa phí xe/tiện ích vào hoá đơn, `IDashboardContributor`, `IScheduledJob`, `INotificationService`).
- Thông báo đẩy: phân hệ chỉ gọi `INotificationService.NotifyAsync` — thông báo tự vào chuông và tự đẩy về điện thoại cư dân (`PushQueue` → `PushDispatcher` chạy nền → `IPushSender`/`FcmPushSender`, dịch theo ngôn ngữ máy). Không gọi Firebase trực tiếp. Khoá Firebase: `secrets/firebase.json` (Docker) / `data/firebase.json`, không commit.
- Service tạo DbContext mỗi thao tác qua `IAppDbFactory` — không inject DbContext vào component Blazor.
- EF: không lọc (`Where`) sau khi đã `Select` sang record — lọc trước rồi mới chiếu (EF không dịch được).
- Đổi model → tạo migration (`dotnet ef migrations add <Ten> -p src/ApartmentManager.Infrastructure -s src/ApartmentManager.Infrastructure -o Persistence/Migrations`). Không sửa migration đã chạy.
- MudBlazor 9: chú ý cảnh báo `MUD0002` khi build. Tên file trang `.razor` không trùng tên record của phân hệ.
- Không commit `.env`, thư mục `data/`. Tài khoản ngân hàng trong dữ liệu mẫu là giả — đổi trước khi dùng thật.
