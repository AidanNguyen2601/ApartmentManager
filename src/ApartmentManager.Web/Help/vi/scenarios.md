# Kịch bản nghiệp vụ

Mỗi kịch bản mô tả một quy trình từ đầu đến cuối: ai làm, làm ở màn hình nào, kết quả mong đợi. Dùng để đào tạo nhân viên mới và để chạy thử hệ thống với dữ liệu mẫu (tài khoản dùng thử ở cuối trang).

## 1. Thu phí hằng tháng {#sc-billing}

**Người tham gia:** Kỹ thuật (ghi chỉ số) · Kế toán (lập hoá đơn, xác nhận tiền) · Trưởng BQL (phát hành, khoá sổ) · Cư dân (thanh toán trên app).

1. **Kỹ thuật** vào *Phí & hoá đơn › Ghi chỉ số*, chọn kỳ và toà, nhập chỉ số nước mới từng căn (chỉ số cũ tự lấy từ kỳ trước). Căn thay đồng hồ thì tích *Thay đồng hồ*. Bấm **Lưu chỉ số**.
2. **Kế toán** vào *Kỳ phí*, bấm **Lập hoá đơn** kỳ này. Hệ thống tính: phí quản lý (diện tích × đơn giá), nước bậc thang, điện (nếu thu hộ), phí gửi xe theo xe đang gửi, phí tiện ích đã dùng. Cảnh báo hiện nếu còn căn chưa có chỉ số.
3. **Kế toán** mở *Hoá đơn* để kiểm tra; thêm khoản phát sinh hoặc giảm trừ trên từng hoá đơn nháp (*Thêm khoản / giảm trừ*). Cần sửa nhiều thì sửa chỉ số rồi bấm **Lập lại**.
4. **Trưởng BQL** bấm **Phát hành** ở *Kỳ phí*. Cư dân nhận thông báo và thấy hoá đơn kèm mã VietQR trên app. Sau khi phát hành không lập lại được.
5. Cư dân thanh toán (xem kịch bản 2). Thu tiền mặt tại quầy: Kế toán mở hoá đơn, bấm **Ghi nhận thu**.
6. **Kế toán** theo dõi *Công nợ*, nhắc căn còn nợ; hệ thống tự nhắc hoá đơn quá hạn hằng tuần.
7. Cuối kỳ **Trưởng BQL** bấm **Khoá sổ**. Hoá đơn chưa thu vẫn nằm ở Công nợ.

**Kết quả kiểm tra:** báo cáo *Doanh thu phí theo kỳ* có kỳ mới; *Công nợ theo tuổi nợ* phản ánh đúng các căn chưa đóng.

## 2. Cư dân chuyển khoản bằng VietQR {#sc-payment}

1. Cư dân mở hoá đơn trên app, quét **mã VietQR** bằng app ngân hàng: số tiền và nội dung chuyển khoản đã điền sẵn.
2. Chuyển xong, cư dân bấm **Tôi đã chuyển khoản**.
3. **Kế toán** vào *Thanh toán* (tab *Chờ xác nhận*), đối chiếu sao kê ngân hàng theo nội dung chuyển khoản, bấm **Xác nhận** (nhập mã giao dịch nếu có). Hoá đơn tự cập nhật đã thu; cư dân nhận thông báo.
4. Không thấy tiền trên sao kê: bấm **Từ chối** và ghi lý do (cư dân sẽ thấy).

## 3. Phản ánh từ cư dân đến khi đóng {#sc-ticket}

1. Cư dân gửi phản ánh trên app (kèm ảnh), hoặc **CSKH** ghi nhận từ hotline / quầy ở *Phản ánh - Yêu cầu › Ghi nhận phản ánh*.
2. **CSKH / Trưởng BQL** mở phản ánh, chọn **người xử lý** và **mức ưu tiên**. Hạn xử lý (SLA) tự tính: khẩn cấp 4 giờ, cao 24 giờ, bình thường 3 ngày, thấp 7 ngày.
3. **Kỹ thuật** nhận thông báo, bấm **Bắt đầu xử lý**, trao đổi với cư dân (hoặc ghi chú nội bộ cư dân không thấy), xử lý xong bấm **Báo đã xử lý** và ghi kết quả.
4. Cư dân **đánh giá sao** trên app. Dưới 3★ phản ánh tự **mở lại** để xử lý tiếp; từ 3★ trở lên phản ánh đóng.
5. Hệ thống nhắc phản ánh quá hạn. Theo dõi ở báo cáo *Hiệu suất xử lý theo nhân viên* và *Phản ánh đang quá hạn*.

## 4. Đón cư dân mới {#sc-move-in}

1. **CSKH** mở *Căn hộ*, chọn căn, bấm **Thêm nhân khẩu**: nhập người mới hoặc chọn cư dân đã có hồ sơ; chọn quan hệ, chủ hộ, ngày chuyển đến, tình trạng tạm trú.
2. Ở trang cư dân, bấm **Cấp tài khoản**: tên đăng nhập là số điện thoại, mật khẩu tạm hiện một lần — gửi riêng cho cư dân (SMS/Zalo).
3. Đăng ký xe ở tab *Phương tiện* của căn: biển số, số thẻ. Phí gửi xe tự vào hoá đơn tháng.
4. Cư dân chuyển đi: sửa nhân khẩu, nhập **ngày chuyển đi** (không nên xoá để giữ lịch sử); khoá tài khoản app nếu cần.

## 5. Đặt tiện ích {#sc-amenity}

1. Cư dân chọn tiện ích, ngày, khung giờ trên app. Hệ thống **chặn trùng giờ** ngay ở cơ sở dữ liệu.
2. Tiện ích cần duyệt: **CSKH** vào *Tiện ích & đặt chỗ › Lượt đặt*, bấm **Duyệt** hoặc **Từ chối** (kèm lý do). Cư dân nhận thông báo.
3. Có thể **Đặt hộ cư dân** khi cư dân gọi điện.
4. Phí tiện ích của lượt đã duyệt tự vào hoá đơn kỳ sử dụng.

## 6. Khách ra vào và bưu phẩm {#sc-security}

1. Cư dân đăng ký khách trên app, nhận **mã 6 ký tự / QR** gửi cho khách.
2. **Bảo vệ** vào *An ninh › Khách ra vào*, nhập mã khách ở ô *Kiểm tra mã khách*, bấm **Cho vào**; cư dân nhận thông báo. Khách ra: **Check-out**.
3. Khách không đăng ký trước: bấm **Khách vãng lai**, nhập thông tin và căn đến.
4. Bưu phẩm: *An ninh › Bưu phẩm › Nhận bưu phẩm*, chọn căn, đơn vị vận chuyển, vị trí kệ → cư dân nhận thông báo. Cư dân đến lấy: bấm **Giao** và ghi tên người nhận; quá hạn thì **Hoàn**.

## 7. Thông báo cư dân {#sc-notice}

1. **CSKH** soạn thông báo ở *Thông báo cư dân*: loại, toà nhận (bỏ trống = toàn dự án), ghim, yêu cầu xác nhận đã đọc, ngày hết hạn. Lưu nháp.
2. **Trưởng BQL** kiểm tra và bấm **Đăng**; thông báo hiện ở mục *Thông báo BQL*, chuông thông báo trong app và được **đẩy về điện thoại** cư dân (khi hệ thống đã cấu hình Firebase — xem *App cư dân › Thông báo trên điện thoại*).
3. Theo dõi **Mức độ tiếp cận** (số tài khoản đã đọc / đã xác nhận) và báo cáo *Mức độ tiếp cận thông báo*.

## 8. Bảo trì thiết bị {#sc-maintenance}

1. **Kỹ thuật** khai báo thiết bị ở *Vận hành › Thiết bị* (nhóm, vị trí, bảo hành, đơn vị bảo trì).
2. Lập **kế hoạch bảo trì** (công việc, chu kỳ, hạng mục kiểm tra) ở *Lịch bảo trì*. Hệ thống nhắc trước hạn.
3. Thực hiện xong bấm **Đã thực hiện**, ghi nhật ký (nội dung, người thực hiện, chi phí, kết quả); hạn kế tiếp tự dời theo chu kỳ.
4. Thiết bị hỏng đột xuất: ghi nhật ký *Sửa chữa* và cập nhật trạng thái thiết bị.
5. Theo dõi chi phí ở báo cáo *Chi phí bảo trì theo nhóm thiết bị / theo tháng*.

## 9. Phân quyền nhân viên mới {#sc-permissions}

1. **Quản trị** vào *Thiết lập › Nhân viên BQL › Thêm nhân viên*: thông tin, **vai trò** (nhóm quyền), **dự án** được phân công. Mật khẩu ban đầu hiện một lần.
2. Cần khác vai trò một chút: tab **Quyền riêng** → *Cấp thêm* hoặc *Chặn* từng quyền (cột *Hiệu lực* cho thấy kết quả).
3. Chỉ cho làm việc với một số toà: tab **Vùng dữ liệu** → chọn toà. Không chọn toà nào = mọi toà của dự án.
4. Xem tổng thể ở *Vai trò & quyền › Ma trận phân quyền*; tích ô để cấp / bỏ quyền cho cả vai trò.
5. Mọi thao tác đăng nhập, thêm, sửa, xoá đều ghi ở *Nhật ký thao tác*.

## 10. Báo cáo và báo cáo động {#sc-reports}

1. Vào *Báo cáo*, chọn báo cáo, chỉnh **Từ ngày / Đến ngày** hoặc **Từ kỳ / Đến kỳ**, bấm **Xem báo cáo**. Rê chuột vào biểu đồ để xem số; bấm **Xuất CSV (Excel)** nếu có quyền xuất.
2. **Quản trị** tạo báo cáo riêng ở *Thiết kế báo cáo*: viết câu lệnh SELECT trên các view `report.*` (danh sách bên phải), **Chạy thử**, chọn biểu đồ, chọn ai được xem, **Lưu**.
3. Ghim báo cáo lên trang chủ: *Tổng quan › Tuỳ chỉnh trang › Thêm widget*.

## Tài khoản dùng thử {#sc-demo}

Mật khẩu chung `Demo@2026`: `truongbql` (Trưởng BQL), `ketoan` (Kế toán), `thungan` (thu ngân — bị chặn lập hoá đơn), `cskh`, `kythuat`, `baove`, `baove2` (chỉ toà B), `truongca` (được cấp thêm quyền xem cư dân). Cư dân thử trên app: `0901234567` (cách dùng app xem phần *App cư dân* cuối trang trợ giúp).
