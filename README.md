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
| `truongbql` | Trưởng BQL: điều hành, **phát hành hoá đơn, đăng thông báo** | Sunrise Riverside, Green Park |
| `ketoan` | Kế toán: bảng giá, lập hoá đơn nháp, xác nhận chuyển khoản (không phát hành) | cả hai |
| `thungan` | Thu ngân: vai trò Kế toán nhưng **bị chặn** lập hoá đơn & ghi chỉ số (quyền riêng) | Sunrise Riverside |
| `cskh` | CSKH / lễ tân: cư dân, phản ánh, duyệt tiện ích, soạn thông báo | Sunrise Riverside |
| `cskh2` | CSKH / lễ tân | Green Park |
| `kythuat`, `kythuat2` / `kythuat3` | Kỹ thuật: xử lý phản ánh, bảo trì, ghi chỉ số | Sunrise Riverside / Green Park |
| `baove` | Bảo vệ: khách ra vào, bưu phẩm | Sunrise Riverside |
| `baove2` | Bảo vệ **chỉ trực Toà B** (vùng dữ liệu theo toà) | Sunrise Riverside |
| `truongca` | Trưởng ca bảo vệ: vai trò Bảo vệ, **được cấp thêm** quyền xem cư dân | Sunrise Riverside |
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
| Quản trị | Nhân viên, vai trò (nhóm quyền) + ma trận phân quyền, quyền riêng từng người (cấp thêm / chặn), vùng dữ liệu theo toà, phân công dự án, danh mục, nhật ký thao tác (đăng nhập, thêm/sửa/xoá) |
| Báo cáo | 19 báo cáo chuẩn (doanh thu theo kỳ / loại phí, tuổi nợ, thu tiền theo ngày, tiêu thụ nước, lấp đầy, nhân khẩu, xe, phản ánh, hiệu suất xử lý, tiện ích, khách, bưu phẩm, tiếp cận thông báo, chi phí và lịch bảo trì) có biểu đồ, lọc theo ngày / kỳ, xuất CSV mở bằng Excel; báo cáo động: quản trị viên viết câu lệnh SELECT trên các view `report.*` |
| Trợ giúp & song ngữ | Trang Trợ giúp: 10 kịch bản nghiệp vụ từ đầu đến cuối + hướng dẫn từng màn hình (nút ? cạnh tiêu đề mỗi trang) + hướng dẫn App cư dân để BQL hỗ trợ cư dân. Giao diện Tiếng Việt / English ở cả web (chọn trên thanh trên cùng, trang đăng nhập hoặc Tuỳ chỉnh giao diện; lưu theo tài khoản) và app cư dân (lưu trên máy); mặc định tiếng Việt |
| Thông báo | Chuông thông báo trên web và app; thông báo đẩy về điện thoại cư dân qua Firebase (khi đã cấu hình); email nếu có SMTP |
| Tổng quan | Trang chủ theo widget: mỗi người tự thêm / bỏ / kéo thả / đổi độ rộng; widget là chỉ số, việc cần xử lý, thu phí, lối tắt hoặc bất kỳ báo cáo nào được xem |
| Giao diện | Mỗi người tự chọn vị trí menu (trái/phải/trên/dưới), màu chủ đạo, phông / cỡ chữ, sáng/tối; lưới 20/50/100 dòng, ẩn/hiện, kéo thả, đổi độ rộng cột (lưu theo người) |

**Phân quyền:** quyền hiệu lực = quyền các vai trò + quyền cấp thêm − quyền bị chặn. Nhân viên được phân công một số toà chỉ thấy và thao tác căn hộ, cư dân, xe, hoá đơn, phản ánh, khách, bưu phẩm, thiết bị của các toà đó (kiểm tra ở tầng service, không chỉ ẩn menu); thao tác toàn dự án như lập / phát hành kỳ phí chỉ dành cho người không bị giới hạn toà. Đổi vai trò / quyền / toà của một người thì người đó phải đăng nhập lại.

**Báo cáo động an toàn:** câu lệnh chạy trên kết nối riêng bằng tài khoản PostgreSQL `rpt_<tên database>` chỉ được đọc các view schema `report` (đã lọc theo dự án / toà của người xem, không có mật khẩu hay CCCD), giao dịch chỉ đọc, tối đa 15 giây và 5.000 dòng, một câu SELECT. Mật khẩu tài khoản này ngẫu nhiên, đổi mỗi lần khởi động; tài khoản database của ứng dụng cần quyền CREATEROLE (Docker mặc định có), nếu không chức năng báo cáo tự tắt.

**Dữ liệu mẫu** (`SEED_DEMO=true`): 2 dự án, 6 kỳ phí có công nợ nhiều độ tuổi, ~50 phản ánh có trao đổi, đặt tiện ích, khách ra vào và bưu phẩm 30 ngày, thông báo có lượt đọc, thiết bị và nhật ký bảo trì 12 tháng. Phần bổ sung chạy một lần, kể cả trên database cũ.

Việc chạy nền: nhắc hoá đơn quá hạn (mỗi tuần), nhắc phản ánh quá SLA, nhắc bảo trì đến hạn, hết hạn mã khách.

## Quy trình thu phí hằng tháng

1. **Ghi chỉ số** nước (và điện nếu BQL thu hộ) — chỉ số cũ tự lấy từ kỳ trước.
2. **Kỳ phí → Lập hoá đơn**: phí quản lý (m² × đơn giá) + nước bậc thang + điện + gửi xe + tiện ích. Lập lại được khi còn nháp.
3. Kiểm tra, thêm khoản phát sinh / giảm trừ → **Phát hành**: cư dân nhận thông báo trên app.
4. Cư dân quét VietQR và bấm *Tôi đã chuyển khoản* → **Thanh toán** hiện khoản chờ xác nhận → kế toán xác nhận (hoặc ghi nhận thu tiền mặt).
5. **Công nợ** theo dõi căn chưa đóng; **Khoá sổ** kỳ khi xong.

## App cư dân

App Flutter trong `mobile/resident_app` (cách build, cấu hình Android/iOS, cấu trúc mã: xem `mobile/resident_app/README.md`).

- **Chức năng:** hoá đơn & chuyển khoản VietQR, phản ánh kèm ảnh và đánh giá sao, đặt tiện ích, thông báo BQL (xác nhận đã đọc), đăng ký khách (mã + QR), bưu phẩm, hộ gia đình & xe, chuông thông báo. Một tài khoản dùng cho mọi căn cư dân đang ở / sở hữu.
- **Tài khoản:** BQL cấp ở *Cư dân › hồ sơ › Cấp tài khoản* — tên đăng nhập là số điện thoại, mật khẩu tạm gửi riêng, cư dân đổi khi đăng nhập lần đầu. Cấp lại mật khẩu / khoá tài khoản cũng ở đó.
- **Song ngữ:** cư dân chọn Tiếng Việt / English trong app; app gửi header `Accept-Language` để máy chủ trả thông báo lỗi đúng ngôn ngữ.
- **API:** `/api/v1`, xác thực JWT Bearer, chỉ dành cho tài khoản cư dân và chỉ truy cập căn hộ của chính họ. Tài liệu OpenAPI: `/api/openapi/v1.json`.
- **Thông báo đẩy** (Firebase Cloud Messaging, Android + iOS): mọi thông báo gửi cư dân (hoá đơn phát hành, phản ánh cập nhật, lượt đặt được duyệt, khách đã vào, bưu phẩm, thông báo BQL...) vừa vào chuông trong app vừa đẩy về điện thoại, đúng ngôn ngữ app trên máy đó. Gửi chạy nền, không làm chậm thao tác của BQL. **Bật:** lưu file khoá tài khoản dịch vụ Firebase thành `secrets/firebase.json` (Docker; `data/firebase.json` khi chạy trực tiếp) rồi chạy lại web — không có file thì tự tắt. Phần cấu hình app: xem README của app.
- **Hướng dẫn sử dụng** cho BQL: trang *Trợ giúp › App cư dân* trên web.
- Thử nhanh: chạy Docker như trên, đăng nhập app bằng `0901234567` / `Demo@2026` (máy ảo Android dùng máy chủ `http://10.0.2.2:8170`).

## Phát triển

```bash
dotnet build ApartmentManager.slnx
APARTMENT_TEST_DB="Host=localhost;Username=postgres;Password=postgres" dotnet test --project tests/ApartmentManager.Tests
cd src/ApartmentManager.Web && dotnet run     # http://localhost:5080, cần PostgreSQL local
```

Cấu trúc: `src/ApartmentManager.SharedKernel` (giao diện dùng chung) · `Modules.Core` (dự án, căn hộ, người dùng, quyền, thông báo, file) · `Modules.Residents | Billing | Helpdesk | Amenities | Notices | Security | Operations` · `Infrastructure` (DbContext, migration, dữ liệu mẫu, job) · `Web` (Blazor + API) · `Modules.Reports` (bộ máy báo cáo, view `report.*`, báo cáo chuẩn) · `tests` (62 test: VietQR/CRC, nước bậc thang, luồng hoá đơn → chuyển khoản → xác nhận, phân quyền dự án/cư dân, quyền riêng và vùng dữ liệu theo toà, phản ánh, chống trùng giờ, khách, thông báo, dữ liệu mẫu, báo cáo & chặn câu lệnh vượt quyền, song ngữ đủ bản dịch, trợ giúp đủ mọi màn hình, thông báo đẩy qua Firebase giả lập).
