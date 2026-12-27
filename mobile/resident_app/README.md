# App Cư dân (Flutter)

App di động cho cư dân của hệ thống Quản lý chung cư. Gọi API `/api/v1` của web BQL; tài khoản do BQL cấp theo số điện thoại.

## Chức năng

- **Đăng nhập** bằng số điện thoại, đổi mật khẩu tạm ở lần đầu, chọn căn hộ (một tài khoản dùng cho mọi căn đang ở / sở hữu), đổi căn trong *Tài khoản*.
- **Trang chủ:** số tiền cần thanh toán, lối tắt có số việc đang chờ, hotline BQL, chuông thông báo.
- **Hoá đơn:** chi tiết từng khoản, mã VietQR, chép số tài khoản / nội dung, *Tôi đã chuyển khoản*, lịch sử thanh toán (chờ xác nhận / đã xác nhận / từ chối).
- **Phản ánh:** gửi theo loại và mức độ, chụp / chọn ảnh, trao đổi với BQL, đánh giá sao (dưới 3★ mở lại).
- **Tiện ích:** chọn ngày, khung giờ liền nhau, số khách; xem và huỷ lượt đặt (trước giờ dùng ít nhất 2 tiếng).
- **Thông báo BQL:** ghim, chưa đọc, xác nhận đã đọc.
- **Khách:** đăng ký (cả khách nhiều ngày), mã 6 ký tự + QR cho bảo vệ, huỷ đăng ký.
- **Bưu phẩm**, **Hộ gia đình & xe** (chỉ xem).
- **Ngôn ngữ:** Tiếng Việt / English.

Hướng dẫn sử dụng chi tiết (để BQL hỗ trợ cư dân): trang *Trợ giúp › App cư dân* trên web.

## Tạo project và chạy

Mã nguồn chỉ gồm `lib/` và `pubspec.yaml`. Tạo phần nền tảng Android/iOS một lần:

```bash
cd mobile/resident_app
flutter create . --org vn.quanlychungcu --project-name resident_app --platforms android,ios
flutter pub get
flutter run
```

Sau khi `flutter create`:

- **Android** – `android/app/src/main/AndroidManifest.xml`: thêm `<uses-permission android:name="android.permission.INTERNET"/>` (ngoài thẻ `<application>`). Nếu máy chủ chạy `http://` (chưa có HTTPS) thêm `android:usesCleartextTraffic="true"` vào thẻ `<application>`.
- **iOS** – `ios/Runner/Info.plist`: thêm `NSCameraUsageDescription` và `NSPhotoLibraryUsageDescription` (chụp/chọn ảnh phản ánh); dùng `http://` khi thử thì thêm `NSAppTransportSecurity` → `NSAllowsArbitraryLoads = true` (bỏ khi lên HTTPS).

## Máy chủ và tài khoản thử

Màn hình đăng nhập → *Cài đặt máy chủ*: máy ảo Android dùng `http://10.0.2.2:8170`; điện thoại thật dùng IP máy chạy Docker trong cùng mạng Wi-Fi, ví dụ `http://192.168.1.10:8170`. Triển khai thật nên đặt sau HTTPS (reverse proxy).

Tài khoản thử (dữ liệu mẫu): `0901234567` / `Demo@2026`, căn A-02.01 dự án Sunrise Riverside.

Cư dân thật: BQL vào web *Cư dân › hồ sơ cư dân › Cấp tài khoản* (cư dân cần có số điện thoại và đang ở một căn). Mật khẩu tạm hiện một lần, gửi riêng cho cư dân.

## Ngôn ngữ (Việt / Anh)

Chọn *Tiếng Việt / English* ở màn hình đăng nhập hoặc **Tài khoản → Ngôn ngữ** (lưu trên máy, mặc định tiếng Việt).

- Chữ giao diện viết tiếng Việt trong `tr('...')`; bản tiếng Anh thêm vào bảng `_en` trong `lib/i18n.dart` (khoá = câu tiếng Việt, câu có số liệu dùng `{0}`: `tr('Căn {0}', [code])`). Một câu cần hai bản tiếng Anh khác nhau thì dùng khoá có ngữ cảnh `'ngữ_cảnh|câu'`.
- Không đặt `const` trước widget có `tr(...)` bên trong (lỗi biên dịch).
- App gửi header `Accept-Language` theo ngôn ngữ đã chọn → máy chủ trả thông báo lỗi tiếng Anh (dùng chung bảng dịch `en.json` của web).
- Dữ liệu do BQL / cư dân nhập (tiêu đề, nội dung thông báo, tên danh mục...) giữ nguyên, không dịch.

## Cấu trúc mã

| File | Nội dung |
| --- | --- |
| `lib/main.dart` | Khởi động: nạp ngôn ngữ, phiên đăng nhập; `MaterialApp` dựng lại khi đổi ngôn ngữ |
| `lib/api.dart` | Gọi REST `/api/v1` (JWT Bearer, `Accept-Language`), lưu token / máy chủ / căn đã chọn (`shared_preferences`), định dạng tiền và ngày |
| `lib/i18n.dart` | Song ngữ: `tr()`, bảng dịch `_en`, `appLang`, lưu lựa chọn |
| `lib/widgets.dart` | Dùng chung: `AsyncView` (tải, lỗi, thử lại, kéo làm mới), `EmptyState`, `Chip2`, `runAction`, `confirmDialog`, `LanguageSwitch`, `AuthImage` |
| `lib/screens/login.dart` | Đăng nhập, cài đặt máy chủ, chọn ngôn ngữ |
| `lib/screens/home.dart` | Chọn căn hộ, trang chủ |
| `lib/screens/account.dart` | Tài khoản, đổi mật khẩu, ngôn ngữ, đổi căn, đăng xuất |
| `lib/screens/invoices.dart` | Hoá đơn, VietQR, báo chuyển khoản |
| `lib/screens/tickets.dart` | Phản ánh, ảnh, trao đổi, đánh giá |
| `lib/screens/amenities.dart` | Tiện ích, đặt / huỷ lượt |
| `lib/screens/notices.dart` | Thông báo BQL |
| `lib/screens/visits.dart` | Đăng ký khách, mã QR |
| `lib/screens/others.dart` | Bưu phẩm, hộ gia đình & xe, chuông thông báo |

## API

Máy chủ: `src/ApartmentManager.Web/Api/MobileApi.cs`; tài liệu OpenAPI: `http://<máy chủ>/api/openapi/v1.json`.

- `POST /api/v1/auth/login` (`userName` = số điện thoại, `password`) → `token` JWT; các yêu cầu sau gửi `Authorization: Bearer <token>`.
- Chỉ tài khoản cư dân gọi được; mọi đường dẫn theo căn (`/apartments/{id}/...`) kiểm tra căn đó thuộc cư dân.
- Lỗi nghiệp vụ trả JSON `{ "message": "..." }` (400 / 403 / 404) theo ngôn ngữ của `Accept-Language`; 401 → app tự về màn hình đăng nhập.

## Kiểm tra trước khi phát hành

```bash
flutter analyze      # phải sạch
flutter run          # thử cả hai ngôn ngữ với tài khoản thử
```

Đi qua: đăng nhập → đổi ngôn ngữ → mở hoá đơn và mã VietQR → gửi phản ánh kèm ảnh → đặt rồi huỷ tiện ích → đăng ký khách → xác nhận thông báo → chuông thông báo.

## Lỗi hay gặp

- **Không kết nối được máy chủ:** sai địa chỉ máy chủ, điện thoại khác mạng Wi-Fi, hoặc Android chặn `http://` (thiếu `usesCleartextTraffic`).
- **"Tài khoản chưa gắn với căn hộ nào":** cư dân chưa là nhân khẩu của căn nào, hoặc đã có ngày chuyển đi.
- **Ảnh QR / ảnh đính kèm không hiện:** token hết hạn — đăng nhập lại.
