# Hướng dẫn cho Claude Code

- Dự án: Quản lý chung cư (nhiều dự án/toà) — .NET 11 modular monolith (Blazor Server + MudBlazor 9 cho BQL, Minimal API cho app cư dân), PostgreSQL 19, app Flutter cư dân trong `mobile/resident_app`.
- Ngôn ngữ giao diện & thông báo lỗi: tiếng Việt. Chủ dự án là PM, không chuyên code: giải thích thay đổi ngắn gọn bằng tiếng Việt.
- Build: `dotnet build ApartmentManager.slnx`; test: `dotnet test --project tests/ApartmentManager.Tests` (biến `APARTMENT_TEST_DB` trỏ PostgreSQL; không có thì test tích hợp tự bỏ qua).
- Đa dự án: nhân viên chọn dự án (claim `proj`), mọi service nghiệp vụ gọi `me.RequireProject()`; cư dân (claim `kind=resident`) chỉ truy cập căn hộ của mình qua `IResidentAccess`.
- Phân hệ không tham chiếu lẫn nhau; giao tiếp qua `SharedKernel` (`IBillableSource` đưa phí xe/tiện ích vào hoá đơn, `IDashboardContributor`, `IScheduledJob`, `INotificationService`).
- Service tạo DbContext mỗi thao tác qua `IAppDbFactory` — không inject DbContext vào component Blazor.
- EF: không lọc (`Where`) sau khi đã `Select` sang record — lọc trước rồi mới chiếu (EF không dịch được).
- Đổi model → tạo migration (`dotnet ef migrations add <Ten> -p src/ApartmentManager.Infrastructure -s src/ApartmentManager.Infrastructure -o Persistence/Migrations`). Không sửa migration đã chạy.
- MudBlazor 9: chú ý cảnh báo `MUD0002` khi build. Tên file trang `.razor` không trùng tên record của phân hệ.
- Không commit `.env`, thư mục `data/`. Tài khoản ngân hàng trong dữ liệu mẫu là giả — đổi trước khi dùng thật.
