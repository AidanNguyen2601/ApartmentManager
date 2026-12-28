# App cư dân

Hướng dẫn dùng app Cư dân trên điện thoại, để Ban quản lý hỗ trợ cư dân. Thao tác của cư dân trên app hiện ngay ở các màn hình tương ứng trên web (hoá đơn, phản ánh, đặt tiện ích, khách...).

## Cấp tài khoản cho cư dân {#app-account}

1. Mở *Cư dân*, chọn cư dân (phải có **số điện thoại** và đang ở một căn hộ của dự án).
2. Ở khung *Tài khoản app Cư dân*, bấm **Cấp tài khoản**. Tên đăng nhập là số điện thoại; **mật khẩu tạm** chỉ hiện một lần, gửi riêng cho cư dân qua SMS / Zalo.
3. Cư dân quên mật khẩu: bấm **Cấp lại mật khẩu** và gửi mật khẩu tạm mới.
4. Cư dân chuyển đi hoặc cần tạm ngưng: bấm **Khoá tài khoản** (bấm **Mở khoá** để dùng lại).

> Một tài khoản dùng được cho mọi căn hộ cư dân đang ở hoặc sở hữu. Cột *App cư dân* ở danh sách *Cư dân* cho biết ai đã có tài khoản.

## Cài app và kết nối máy chủ {#app-setup}

- Cài app Cư dân do Ban quản lý cung cấp (Android / iOS).
- Lần đầu mở app, bấm **Cài đặt máy chủ** ở màn hình đăng nhập và nhập địa chỉ do BQL thông báo, ví dụ `https://cudan.tenduan.vn`. Chỉ cần làm một lần.
- App báo *Không kết nối được máy chủ*: kiểm tra mạng của điện thoại và địa chỉ máy chủ.

## Đăng nhập, mật khẩu và ngôn ngữ {#app-login}

1. Nhập **số điện thoại** và **mật khẩu tạm**, bấm **Đăng nhập**.
2. Lần đầu đăng nhập, app mời **đổi mật khẩu** (ít nhất 8 ký tự, có chữ và số). Có thể bấm *Để sau*, nhưng nên đổi ngay.
3. Cư dân có nhiều căn hộ: chọn căn cần xem. App nhớ căn đã chọn; đổi căn ở **Tài khoản › Đổi căn hộ**.
4. **Ngôn ngữ:** chọn *Tiếng Việt* hoặc *English* ở màn hình đăng nhập hoặc **Tài khoản › Ngôn ngữ**. App và thông báo lỗi đổi theo; nội dung do BQL soạn (thông báo, tên danh mục...) giữ nguyên như khi nhập.
5. **Tài khoản › Đổi mật khẩu** để đổi mật khẩu; **Đăng xuất** khi dùng máy người khác.

> Nhập sai mật khẩu 5 lần liên tiếp, tài khoản tạm khoá 15 phút. Phiên đăng nhập hết hạn thì app tự đưa về màn hình đăng nhập.

## Trang chủ {#app-home}

- Ô trên cùng cho biết **số tiền cần thanh toán** (bấm để mở hoá đơn và quét VietQR), hoặc *Không có khoản phải trả*.
- Các lối tắt: **Hoá đơn**, **Phản ánh**, **Tiện ích**, **Thông báo BQL**, **Khách**, **Bưu phẩm**, **Hộ gia đình & xe**. Số trên biểu tượng là việc đang chờ (hoá đơn chưa trả, phản ánh đang mở, lượt đặt sắp tới, thông báo chưa đọc, bưu phẩm chờ nhận).
- **Hotline Ban quản lý** (nếu dự án đã khai báo): bấm để gọi.
- Chuông trên cùng: thông báo cá nhân (hoá đơn mới, phản ánh được cập nhật, lượt đặt được duyệt, khách đã vào...). Bấm từng thông báo để đánh dấu đã đọc, hoặc **Đọc hết**.

## Thông báo trên điện thoại {#app-push}

- Mọi thông báo gửi cư dân (hoá đơn phát hành, phản ánh được cập nhật, lượt đặt được duyệt / từ chối, khách đã vào, bưu phẩm đến, thông báo BQL vừa đăng...) vừa vào chuông trong app vừa **hiện trên điện thoại**, kể cả khi app đang tắt.
- Lần đầu đăng nhập, app hỏi **cho phép thông báo** — cư dân chọn *Cho phép*. Lỡ từ chối thì bật lại trong *Cài đặt › Ứng dụng › Cư dân › Thông báo* của điện thoại.
- Bấm vào thông báo: app mở màn hình *Thông báo*. Khi đang dùng app, thông báo hiện thành dải ở cuối màn hình, bấm **Xem** để mở.
- Thông báo đến **đúng ngôn ngữ** app đang chọn trên máy đó (nội dung do BQL soạn giữ nguyên như khi nhập).
- **Đăng xuất** thì máy đó thôi nhận thông báo. Tài khoản bị khoá không nhận thông báo.

> Thông báo đẩy chỉ hoạt động khi quản trị hệ thống đã cấu hình Firebase (đặt file khoá trên máy chủ). Chưa cấu hình thì cư dân vẫn xem đầy đủ ở chuông trong app.

## Hoá đơn và chuyển khoản VietQR {#app-invoices}

1. **Hoá đơn** liệt kê theo kỳ, kèm hạn thanh toán và trạng thái: *Chưa thanh toán*, *Thanh toán một phần*, *Đã thanh toán*, *Đã huỷ*.
2. Mở hoá đơn để xem từng khoản phí, tổng cộng, đã trả, còn phải trả.
3. Hoá đơn còn nợ có **mã VietQR**: quét bằng app ngân hàng, số tiền và nội dung đã điền sẵn. Có thể chép **số tài khoản** và **nội dung**. Giữ nguyên nội dung để kế toán đối chiếu nhanh.
4. Chuyển xong, bấm **Tôi đã chuyển khoản**, nhập số tiền (và mã giao dịch nếu có). Hoá đơn hiện *chờ BQL xác nhận CK* cho đến khi kế toán xác nhận ở màn hình *Thanh toán*.
5. Mục *Thanh toán* trong hoá đơn hiện từng lần trả: *Chờ xác nhận*, *Đã xác nhận* hoặc *Từ chối* (kèm lý do kế toán ghi).

> Không thấy mã VietQR: hoá đơn đã trả hết hoặc BQL chưa khai báo tài khoản nhận tiền của dự án.

## Phản ánh - Yêu cầu {#app-tickets}

1. Bấm **Gửi phản ánh**: chọn loại, nhập tiêu đề, mô tả, vị trí (nếu ở khu vực chung), mức độ *Thấp / Bình thường / Gấp*, bấm **Gửi**.
2. Mở phản ánh vừa gửi để **Thêm ảnh** (chụp hoặc chọn từ thư viện) — làm được khi phản ánh còn mở.
3. Theo dõi trạng thái: *Mới gửi › Đã tiếp nhận › Đang xử lý › Đã xử lý - chờ đánh giá › Hoàn tất* (hoặc *Từ chối*). Người xử lý và kết quả hiện trong chi tiết.
4. Phần **Trao đổi**: cư dân nhắn BQL và xem trả lời. Ghi chú nội bộ của BQL không hiện trên app.
5. Khi BQL báo đã xử lý, cư dân bấm **Đánh giá kết quả** (1–5 sao, góp ý). **Dưới 3 sao** phản ánh mở lại để BQL xử lý tiếp; từ 3 sao trở lên phản ánh hoàn tất.

## Đặt tiện ích {#app-amenities}

1. **Tiện ích › Đặt chỗ**: danh sách tiện ích kèm giờ mở cửa, phí mỗi khung (hoặc *Miễn phí*) và có *cần BQL duyệt* hay không.
2. Chọn tiện ích, **Đổi ngày** (đặt trước tối đa số ngày BQL cấu hình, mặc định 14), chọn **khung giờ liền nhau** (tối đa theo cấu hình). Khung mờ là đã có người đặt hoặc đã qua.
3. Nhập số khách, ghi chú cho BQL, bấm **Đặt**. Phí (nếu có) tự tính vào hoá đơn kỳ sử dụng.
4. **Lượt đặt của tôi**: *Chờ duyệt*, *Đã xác nhận*, *Từ chối* (kèm lý do), *Đã huỷ*. Cư dân tự **Huỷ** được trước giờ sử dụng ít nhất 2 tiếng; sát giờ hơn thì liên hệ BQL.

> Mỗi căn chỉ có một số lượt đặt sắp tới cho mỗi tiện ích (BQL cấu hình); vượt quá app sẽ báo.

## Thông báo Ban quản lý {#app-notices}

- **Thông báo BQL** hiện các thông báo đã đăng cho dự án / toà của cư dân; thông báo ghim lên đầu, chưa đọc in đậm.
- Mở thông báo là tính *đã đọc*. Thông báo có nhãn **Cần xác nhận**: cư dân bấm **Tôi đã đọc và nắm thông tin**.
- BQL theo dõi số người đã đọc / đã xác nhận ở *Thông báo cư dân › Mức độ tiếp cận*.

## Đăng ký khách {#app-visits}

1. **Khách › Đăng ký khách**: họ tên, số điện thoại, mục đích, số người, biển số xe (nếu gửi xe), ngày đến (trong 30 ngày tới), ghi chú cho bảo vệ.
2. **Khách nhiều ngày** (giúp việc, thợ thi công): bật tuỳ chọn và chọn ngày *Hiệu lực đến* (tối đa 90 ngày).
3. Bấm **Đăng ký & lấy mã**: app hiện **mã 6 ký tự và QR** — gửi cho khách. Bảo vệ quét hoặc nhập mã ở *An ninh › Khách ra vào* để cho vào; cư dân nhận thông báo.
4. Trạng thái: *Chờ đến*, *Đang trong toà*, *Đã ra*, *Đã huỷ*, *Hết hạn*. Bấm vào khách để xem lại mã; **nhấn giữ** khách *Chờ đến* để huỷ đăng ký.

## Bưu phẩm, hộ gia đình và xe {#app-household}

- **Bưu phẩm**: bưu phẩm bảo vệ đã nhận cho căn hộ (đơn vị vận chuyển, mã vận đơn, giờ nhận). *Chờ nhận tại quầy* là đang giữ ở quầy; *Đã nhận* kèm tên người lấy và thời gian.
- **Hộ gia đình & xe**: danh sách nhân khẩu (chủ hộ, quan hệ, ai đã có app) và phương tiện đã đăng ký (biển số, số thẻ). Cư dân chỉ xem; muốn thay đổi thì liên hệ BQL hoặc gửi phản ánh loại *Bãi xe*.

## Câu hỏi thường gặp {#app-faq}

- **"Tài khoản chưa gắn với căn hộ nào"**: cư dân chưa được thêm vào nhân khẩu của căn, hoặc đã có ngày chuyển đi. Kiểm tra ở *Căn hộ › Nhân khẩu*.
- **"Tên đăng nhập hoặc mật khẩu không đúng"**: kiểm tra số điện thoại đúng như trong hồ sơ; quên mật khẩu thì **Cấp lại mật khẩu**. Tài khoản bị khoá ở web thì **Mở khoá**.
- **Đã chuyển khoản nhưng hoá đơn chưa cập nhật**: kế toán cần xác nhận ở *Thanh toán › Chờ xác nhận*.
- **Không thấy thông báo mới**: thông báo phải được *Đăng* (không phải bản nháp), còn hạn và gửi đúng toà của cư dân.
- **Điện thoại không hiện thông báo** (trong chuông vẫn có): cư dân chưa cho phép thông báo cho app trong Cài đặt điện thoại, chế độ tiết kiệm pin chặn app, hoặc hệ thống chưa cấu hình Firebase. Đăng xuất rồi đăng nhập lại để app đăng ký lại.
- **Cư dân dùng tiếng Anh**: chọn *English* ở màn hình đăng nhập hoặc *Tài khoản › Ngôn ngữ*.
