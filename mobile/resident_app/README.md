# App Cư dân (Flutter)

Màn hình: đăng nhập bằng SĐT (đổi mật khẩu lần đầu) · chọn căn hộ · trang chủ (số tiền cần trả, lối tắt) · **Hoá đơn** (chi tiết, mã VietQR, chép số TK/nội dung, *Tôi đã chuyển khoản*) · **Phản ánh** (gửi, chụp ảnh, trao đổi, đánh giá sao) · **Tiện ích** (chọn ngày, khung giờ, đặt/huỷ) · **Thông báo BQL** (xác nhận đã đọc) · **Khách** (đăng ký, mã + QR cho bảo vệ) · **Bưu phẩm** · **Hộ gia đình & xe** · chuông thông báo.

## Ngôn ngữ (Việt / Anh)

Chọn *Tiếng Việt / English* ở màn hình đăng nhập hoặc **Tài khoản → Ngôn ngữ** (lưu trên máy, mặc định tiếng Việt).

- Chữ giao diện viết tiếng Việt trong `tr('...')`; bản tiếng Anh thêm vào bảng `_en` trong `lib/i18n.dart` (khoá = câu tiếng Việt, câu có số liệu dùng `{0}`: `tr('Căn {0}', [code])`). Một câu cần hai bản tiếng Anh khác nhau thì dùng khoá có ngữ cảnh `'ngữ_cảnh|câu'`.
- App gửi header `Accept-Language` theo ngôn ngữ đã chọn → máy chủ trả thông báo lỗi tiếng Anh (dùng chung bảng dịch `en.json` của web).
- Dữ liệu do BQL / cư dân nhập (tiêu đề, nội dung thông báo, tên danh mục...) giữ nguyên, không dịch.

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

## Máy chủ

Màn hình đăng nhập → *Cài đặt máy chủ*: máy ảo Android dùng `http://10.0.2.2:8170`; điện thoại thật dùng IP máy chạy Docker trong cùng mạng Wi-Fi, ví dụ `http://192.168.1.10:8170`. Triển khai thật nên đặt sau HTTPS (reverse proxy).

Tài khoản thử: `0901234567` / `Demo@2026`.
