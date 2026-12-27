# Quản lý chung cư

Hệ thống cho **công ty quản lý vận hành nhiều toà nhà / dự án**: web cho Ban quản lý (BQL), app di động cho cư dân, dữ liệu tách theo dự án.

| Thành phần | Công nghệ |
|---|---|
| Web BQL + API app cư dân | .NET 11, Blazor Server + MudBlazor 9, Minimal API (JWT) |
| Cơ sở dữ liệu | PostgreSQL 19 (mỗi phân hệ một schema) |
| App cư dân | Flutter 3.50 / Dart 3.14 (`mobile/resident_app`) |
| Triển khai | Docker Compose (web `:8170`, PostgreSQL `:5452`) |

## Chạy nhanh bằng Docker

```bash
cp .env.example .env        # đổi mật khẩu DB và JWT_KEY
docker compose up -d --build
```
Mở http://localhost:8170. Lần đầu hệ thống tự tạo database và (nếu `SEED_DEMO=true`) 2 dự án mẫu.

### Tài khoản dùng thử (mật khẩu `Demo@2026`, admin dùng `ADMIN_PASSWORD`)

| Tài khoản | Vai trò | Dự án |
|---|---|---|
| `admin` | Quản trị hệ thống, mọi dự án | tất cả |
| `truongbql` | Trưởng BQL | Sunrise Riverside, Green Park |
| `ketoan` | Kế toán: bảng giá, lập hoá đơn, xác nhận chuyển khoản | cả hai |
| `cskh` | CSKH / lễ tân: cư dân, phản ánh, tiện ích, thông báo | Sunrise Riverside |
| `kythuat`, `kythuat2` | Kỹ thuật: xử lý phản ánh, bảo trì, ghi chỉ số | Sunrise Riverside |
| `baove` | Bảo vệ: khách ra vào, bưu phẩm | Sunrise Riverside |
| `0901234567` | **Cư dân** (chỉ đăng nhập app), căn A-02.01 | Sunrise Riverside |

> Tài khoản ngân hàng trong dữ liệu mẫu là **giả**. Vào *Dự án & toà nhà* khai báo tài khoản thu phí thật trước khi phát hành hoá đơn cho cư dân.

## Phân hệ

| Phân hệ | Chức năng chính |
|---|---|
| Dự án & căn hộ | Nhiều dự án, toà, sinh căn hộ theo tầng (A-12.05), diện tích tính phí, trạng thái ở / cho thuê |
| Cư dân & xe | Hồ sơ cư dân (CCCD che số), nhân khẩu từng căn, chủ hộ, tạm trú, xe & thẻ xe, cấp tài khoản app theo SĐT |
| Phí & hoá đơn | Bảng giá (phí quản lý/m², nước bậc thang, điện, gửi xe), ghi chỉ số, lập hoá đơn nháp → phát hành → thu phí → khoá sổ, công nợ |
| Thanh toán VietQR | Mỗi hoá đơn có mã VietQR (chuẩn NAPAS/EMVCo, tự sinh) đúng số tiền & nội dung; cư dân bấm "Tôi đã chuyển khoản", kế toán đối chiếu sao kê rồi xác nhận |
| Phản ánh - yêu cầu | Từ app / hotline / quầy, SLA theo ưu tiên (4h–7 ngày), phân công kỹ thuật, ảnh hiện trường, trao đổi, cư dân đánh giá sao (dưới 3★ tự mở lại) |
| Tiện ích | BBQ, tennis, phòng cộng đồng… đặt theo khung giờ, duyệt / tự động, chống trùng giờ ở mức database; phí tự vào hoá đơn |
| Thông báo cư dân | Theo dự án hoặc từng toà, ghim, yêu cầu xác nhận đã đọc, thống kê tiếp cận |
| An ninh | Cư dân đăng ký khách (mã 6 ký tự + QR), bảo vệ cho vào / check-out, khách vãng lai, bưu phẩm báo cư dân |
| Vận hành | Hồ sơ thiết bị, kế hoạch bảo trì định kỳ, nhật ký, nhắc trước hạn |
| Quản trị | Nhân viên, vai trò × quyền, phân công dự án, danh mục, nhật ký thay đổi (audit) |

Việc chạy nền: nhắc hoá đơn quá hạn (mỗi tuần), nhắc phản ánh quá SLA, nhắc bảo trì đến hạn, hết hạn mã khách.

## Quy trình thu phí hằng tháng

1. **Ghi chỉ số** nước (và điện nếu BQL thu hộ) — chỉ số cũ tự lấy từ kỳ trước.
2. **Kỳ phí → Lập hoá đơn**: phí quản lý (m² × đơn giá) + nước bậc thang + điện + gửi xe + tiện ích. Lập lại được khi còn nháp.
3. Kiểm tra, thêm khoản phát sinh / giảm trừ → **Phát hành**: cư dân nhận thông báo trên app.
4. Cư dân quét VietQR và bấm *Tôi đã chuyển khoản* → **Thanh toán** hiện khoản chờ xác nhận → kế toán xác nhận (hoặc ghi nhận thu tiền mặt).
5. **Công nợ** theo dõi căn chưa đóng; **Khoá sổ** kỳ khi xong.

## App cư dân

Xem `mobile/resident_app/README.md`. App gọi API `/api/v1` (tài liệu OpenAPI: `/api/openapi/v1.json`), đăng nhập bằng số điện thoại do BQL cấp.

## Phát triển

```bash
dotnet build ApartmentManager.slnx
APARTMENT_TEST_DB="Host=localhost;Username=postgres;Password=postgres" dotnet test --project tests/ApartmentManager.Tests
cd src/ApartmentManager.Web && dotnet run     # http://localhost:5080, cần PostgreSQL local
```

Cấu trúc: `src/ApartmentManager.SharedKernel` (giao diện dùng chung) · `Modules.Core` (dự án, căn hộ, người dùng, quyền, thông báo, file) · `Modules.Residents | Billing | Helpdesk | Amenities | Notices | Security | Operations` · `Infrastructure` (DbContext, migration, dữ liệu mẫu, job) · `Web` (Blazor + API) · `tests` (25 test: VietQR/CRC, nước bậc thang, luồng hoá đơn → chuyển khoản → xác nhận, phân quyền dự án/cư dân, phản ánh, chống trùng giờ, khách, thông báo).
