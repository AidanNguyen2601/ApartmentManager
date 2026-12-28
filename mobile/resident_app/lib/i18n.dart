import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// Song ngữ Việt – Anh cho app cư dân (cùng cách làm với web):
/// chữ giao diện viết tiếng Việt trong `tr('...')`, bản tiếng Anh nằm trong bảng [_en] bên dưới
/// (khoá = câu tiếng Việt, câu có số liệu dùng {0}, {1}...). Thiếu bản dịch thì hiện tiếng Việt.
/// Khoá có ngữ cảnh "ngữ_cảnh|câu" khi một câu tiếng Việt cần hai bản tiếng Anh khác nhau.
/// Dữ liệu người dùng / BQL nhập (tên, nội dung thông báo...) không dịch.
/// Máy chủ nhận ngôn ngữ qua header Accept-Language để trả thông báo lỗi đúng ngôn ngữ.

/// Ngôn ngữ đang dùng: 'vi' (mặc định) hoặc 'en'.
final appLang = ValueNotifier<String>('vi');

bool get isEnglish => appLang.value == 'en';

Future<void> loadLanguage() async {
  final p = await SharedPreferences.getInstance();
  appLang.value = p.getString('lang') == 'en' ? 'en' : 'vi';
}

Future<void> setLanguage(String lang) async {
  appLang.value = lang == 'en' ? 'en' : 'vi';
  await (await SharedPreferences.getInstance()).setString('lang', appLang.value);
}

/// Dịch một câu giao diện, điền tham số: tr('Căn {0}', [code]).
String tr(String vi, [List<Object?> args = const []]) {
  var s = isEnglish ? (_en[vi] ?? _plain(vi)) : _plain(vi);
  for (var i = 0; i < args.length; i++) {
    s = s.replaceAll('{$i}', '${args[i] ?? ''}');
  }
  return s;
}

String _plain(String key) {
  final i = key.indexOf('|');
  return i < 0 ? key : key.substring(i + 1);
}

/// Bảng dịch (cho kiểm tra thiếu bản dịch).
Map<String, String> get englishTable => _en;

const _en = <String, String>{
  // Chung
  'Cư dân': 'Resident',
  'Thử lại': 'Retry',
  'Đồng ý': 'OK',
  'Huỷ': 'Cancel',
  'Gửi': 'Send',
  'Đóng': 'Close',
  'Xem': 'View',
  'Ngôn ngữ': 'Language',
  'đ': 'VND',
  'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.': 'Your session has expired. Please sign in again.',
  'Lỗi máy chủ ({0}).': 'Server error ({0}).',
  'Không kết nối được máy chủ. Kiểm tra mạng hoặc địa chỉ máy chủ.': 'Cannot reach the server. Check your network or the server address.',

  // Đăng nhập
  'Hoá đơn, phản ánh, tiện ích và thông báo của toà nhà': 'Invoices, requests, amenities and building notices',
  'Số điện thoại': 'Phone number',
  'Mật khẩu': 'Password',
  'Địa chỉ máy chủ': 'Server address',
  'VD {0}': 'e.g. {0}',
  'Đăng nhập': 'Sign in',
  'Cài đặt máy chủ': 'Server settings',
  'Chưa có tài khoản? Liên hệ Ban quản lý để được cấp tài khoản theo số điện thoại.':
      "Don't have an account? Contact the management office to get one for your phone number.",

  // Trang chủ
  'Chọn căn hộ': 'Choose apartment',
  'Tài khoản chưa gắn với căn hộ nào. Liên hệ Ban quản lý.': 'Your account is not linked to any apartment. Contact the management office.',
  'Căn {0}': 'Apartment {0}',
  'Hoá đơn': 'Invoices',
  'Phản ánh': 'Requests',
  'Tiện ích': 'Amenities',
  'Thông báo BQL': 'Notices',
  'Khách': 'Visitors',
  'Bưu phẩm': 'Parcels',
  'Hộ gia đình & xe': 'Household & vehicles',
  'Cần thanh toán': 'Amount due',
  'Không có khoản phải trả': 'Nothing to pay',
  'Quét VietQR ›': 'Pay with VietQR ›',
  'Hotline Ban quản lý': 'Management hotline',

  // Tài khoản
  'Mật khẩu nhập lại không khớp.': 'The passwords do not match.',
  'Đã đổi mật khẩu. Vui lòng đăng nhập lại.': 'Password changed. Please sign in again.',
  'Đổi mật khẩu': 'Change password',
  'Đây là lần đăng nhập đầu tiên, vui lòng đổi mật khẩu tạm do Ban quản lý cấp.':
      'This is your first sign-in. Please change the temporary password from the management office.',
  'Mật khẩu hiện tại': 'Current password',
  'Mật khẩu mới': 'New password',
  'Ít nhất 8 ký tự, có chữ và số': 'At least 8 characters, with letters and numbers',
  'Nhập lại mật khẩu mới': 'Confirm new password',
  'Để sau': 'Later',
  'Tài khoản': 'Account',
  'Đổi căn hộ': 'Switch apartment',
  'Đăng xuất': 'Sign out',

  // Thông báo BQL
  'notice|Thông báo': 'Notice',
  'Tôi đã đọc và nắm thông tin': 'I have read and understood',
  'Đã xác nhận': 'Confirmed',
  '✓ Bạn đã xác nhận thông báo này': '✓ You have acknowledged this notice',
  'Thông báo Ban quản lý': 'Management notices',
  'Chưa có thông báo.': 'No notifications yet.',
  'Cần xác nhận': 'Needs acknowledgement',

  // Hoá đơn
  'Đã thanh toán': 'Paid',
  'Thanh toán một phần': 'Partially paid',
  'Đã huỷ': 'Cancelled',
  'Chưa thanh toán': 'Unpaid',
  'Chưa có hoá đơn.': 'No invoices yet.',
  'Kỳ {0}': 'Period {0}',
  'Hạn {0}': 'Due {0}',
  'chờ BQL xác nhận CK': 'transfer awaiting confirmation',
  'Báo đã chuyển khoản': 'Report bank transfer',
  'Số tiền đã chuyển': 'Amount transferred',
  'Mã giao dịch (nếu có)': 'Transaction ID (optional)',
  'Kế toán BQL sẽ đối chiếu sao kê và xác nhận.': 'The management accountant will check the bank statement and confirm.',
  'Đã gửi BQL. Hoá đơn sẽ cập nhật khi kế toán xác nhận.': 'Sent to management. The invoice will update once the accountant confirms.',
  'Chi tiết hoá đơn': 'Invoice details',
  'Kỳ {0} · căn {1}': 'Period {0} · apartment {1}',
  'Mã {0} · hạn {1}': 'Code {0} · due {1}',
  'Tổng cộng': 'Total',
  'Còn phải trả': 'Remaining',
  'Quét mã bằng app ngân hàng': 'Scan the code with your banking app',
  'Ngân hàng': 'Bank',
  'Số tài khoản': 'Account number',
  'Chủ tài khoản': 'Account holder',
  'Số tiền': 'Amount',
  'Nội dung': 'Transfer note',
  'Giữ nguyên nội dung chuyển khoản để BQL đối chiếu nhanh.': 'Keep the transfer note unchanged so management can match it quickly.',
  'Tôi đã chuyển khoản': 'I have transferred',
  'Thanh toán': 'Payments',
  'Từ chối': 'Rejected',
  'Chờ xác nhận': 'Awaiting confirmation',
  'Đã chép {0}': 'Copied: {0}',

  // Bưu phẩm, hộ gia đình, thông báo
  'Không có bưu phẩm.': 'No parcels.',
  'item|Bưu phẩm': 'Parcel',
  'Nhận lúc {0}': 'Received {0}',
  'Đã giao cho {0} {1}': 'Picked up by {0} {1}',
  'Chờ nhận tại quầy': 'Waiting at front desk',
  'Đã nhận': 'Picked up',
  'Hộ gia đình & phương tiện': 'Household & vehicles',
  'Nhân khẩu': 'Members',
  'chủ hộ': 'householder',
  'Phương tiện': 'Vehicles',
  'thẻ {0}': 'card {0}',
  'Cần thay đổi nhân khẩu hoặc đăng ký xe? Liên hệ Ban quản lý hoặc gửi Phản ánh loại "Bãi xe".':
      'Need to change household members or register a vehicle? Contact the management office or send a request in the parking category.',
  'Thông báo': 'Notifications',
  'Đọc hết': 'Mark all read',

  // Phản ánh
  'Mới gửi': 'Submitted',
  'Đã tiếp nhận': 'Accepted',
  'Đang xử lý': 'In progress',
  'Đã xử lý - chờ đánh giá': 'Resolved - awaiting rating',
  'Hoàn tất': 'Completed',
  'Phản ánh - Yêu cầu': 'Requests',
  'Gửi phản ánh': 'New request',
  'Chưa có phản ánh nào.': 'No requests yet.',
  'Đã gửi phản ánh tới Ban quản lý.': 'Your request was sent to the management office.',
  'Loại phản ánh': 'Category',
  'Tiêu đề': 'Title',
  'Mô tả chi tiết': 'Details',
  'Vị trí (nếu ở khu vực chung)': 'Location (if in a common area)',
  'Thấp': 'Low',
  'Bình thường': 'Normal',
  'Gấp': 'Urgent',
  'Sau khi gửi, bạn có thể đính kèm ảnh ở màn hình chi tiết phản ánh.': 'After sending, you can attach photos on the request details screen.',
  'Đánh giá kết quả xử lý': 'Rate the resolution',
  'Góp ý (không bắt buộc)': 'Comment (optional)',
  'Dưới 3 sao: phản ánh được mở lại để BQL xử lý tiếp.': 'Below 3 stars: the request is reopened for management to follow up.',
  'Gửi đánh giá': 'Submit rating',
  'Cảm ơn bạn đã đánh giá!': 'Thank you for your rating!',
  'Chụp ảnh': 'Take photo',
  'Chọn từ thư viện': 'Choose from gallery',
  'Không gửi được ảnh ({0}).': 'Could not upload the photo ({0}).',
  'Đã gửi ảnh': 'Photo sent',
  'Chi tiết phản ánh': 'Request details',
  'Vị trí: {0}': 'Location: {0}',
  'Người xử lý: {0}': 'Handled by: {0}',
  'Kết quả: {0}': 'Resolution: {0}',
  'Đánh giá kết quả': 'Rate the resolution',
  'Bạn đã đánh giá {0}★ {1}': 'You rated {0}★ {1}',
  'Ảnh / file ({0})': 'Photos / files ({0})',
  'Thêm ảnh': 'Add photo',
  'Trao đổi': 'Conversation',
  'Bạn': 'You',
  'Ban quản lý': 'Management office',
  'Nhắn Ban quản lý...': 'Message the management office...',

  // Tiện ích
  'Chờ duyệt': 'Pending approval',
  'Đặt chỗ': 'Book',
  'Lượt đặt của tôi': 'My bookings',
  'Dự án chưa mở đặt tiện ích.': 'No amenities are open for booking yet.',
  '{0}/{1} phút': '{0}/{1} min',
  'Miễn phí': 'Free',
  'cần BQL duyệt': 'needs approval',
  'Chưa có lượt đặt.': 'No bookings yet.',
  'Huỷ lượt đặt này?': 'Cancel this booking?',
  'Huỷ lượt': 'Cancel booking',
  'Đã gửi yêu cầu, chờ BQL duyệt.': 'Request sent, awaiting approval.',
  'Đặt chỗ thành công!': 'Booked successfully!',
  'Ngày {0}': 'Date {0}',
  'Đổi ngày': 'Change date',
  'Chọn tối đa {0} khung liền nhau. Khung mờ: đã có người đặt hoặc đã qua.':
      'Choose up to {0} consecutive slots. Greyed out: already booked or in the past.',
  'Số khách': 'Guests',
  'Ghi chú cho BQL': 'Note for management',
  'Chọn khung giờ': 'Choose a time slot',
  'Đặt {0} khung': 'Book {0} slot(s)',
  '{0} (tính vào hoá đơn)': '{0} (added to invoice)',

  // Khách
  'Chờ đến': 'Expected',
  'Đang trong toà': 'In the building',
  'Đã ra': 'Left',
  'Hết hạn': 'Expired',
  'Hiệu lực {0}': 'Valid {0}',
  'Gửi mã này cho khách; bảo vệ quét hoặc nhập mã để cho vào.': 'Send this code to your visitor; security scans or enters it to let them in.',
  'Khách đến căn hộ': 'Visitors',
  'Đăng ký khách': 'Register visitor',
  'Chưa đăng ký khách. Đăng ký trước để khách vào toà nhanh hơn.': 'No visitors registered. Register in advance so visitors get in faster.',
  '{0} người': '{0} people',
  'mã {0}': 'code {0}',
  'Vào {0}': 'Checked in {0}',
  'Huỷ đăng ký khách {0}?': 'Cancel the registration for visitor {0}?',
  'Họ tên khách': 'Visitor name',
  'Số điện thoại khách': 'Visitor phone',
  'Mục đích': 'Purpose',
  'Số người': 'Number of people',
  'Biển số xe (nếu gửi xe)': 'Plate number (if parking)',
  'Ngày đến: {0}': 'Visit date: {0}',
  'Khách nhiều ngày (giúp việc, thợ thi công)': 'Multi-day visitor (housekeeper, contractor)',
  'Hiệu lực đến: {0}': 'Valid until: {0}',
  'Ghi chú cho bảo vệ': 'Note for security',
  'Đăng ký & lấy mã': 'Register & get code',
};
