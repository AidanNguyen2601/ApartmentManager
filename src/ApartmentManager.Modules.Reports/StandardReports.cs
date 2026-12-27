using P = ApartmentManager.SharedKernel.Permissions;

namespace ApartmentManager.Modules.Reports;

/// <summary>Một báo cáo chạy được (chuẩn của hệ thống hoặc do quản trị viên tạo).</summary>
public sealed record ReportInfo(string Code, string Name, string Description, string Group, string Sql, string? RequiredPermission,
    ChartKind Chart, IReadOnlyList<string> ChartValues, bool IsStandard, Guid? Id = null)
{
    public IReadOnlyList<ReportParam> Params => ReportEngine.ParamsOf(Sql);
}

/// <summary>Danh sách báo cáo chuẩn của hệ thống (SQL trên các view schema report).</summary>
public static class StandardReports
{
    private static ReportInfo R(string code, string group, string name, string desc, string? perm, string sql, ChartKind chart = ChartKind.None, params string[] values) =>
        new(code, name, desc, group, sql.Trim(), perm, chart, values, true);

    public static readonly IReadOnlyList<ReportInfo> All =
    [
        // ---------------- Phí & hoá đơn ----------------
        R("doanh-thu-theo-ky", "Phí & hoá đơn", "Doanh thu phí theo kỳ", "Phải thu, đã thu, còn lại và tỷ lệ thu của từng kỳ phí.", P.BillingView, """
            SELECT ten_ky AS "Kỳ", count(*) AS "Số hoá đơn", sum(tong_tien) AS "Phải thu", sum(da_thu) AS "Đã thu", sum(con_lai) AS "Còn lại",
                   round(100.0 * sum(da_thu) / nullif(sum(tong_tien), 0), 1) AS "Tỷ lệ thu %"
            FROM report.hoa_don
            WHERE da_phat_hanh AND trang_thai <> 'Đã huỷ' AND ky BETWEEN @tu_ky AND @den_ky
            GROUP BY ky, ten_ky ORDER BY ky
            """, ChartKind.Bar, "Đã thu", "Còn lại"),

        R("doanh-thu-theo-loai-phi", "Phí & hoá đơn", "Doanh thu theo loại phí", "Tổng tiền từng loại phí (quản lý, nước, gửi xe, tiện ích...) trong khoảng kỳ.", P.BillingView, """
            SELECT loai_phi AS "Loại phí", count(DISTINCT ma_hoa_don) AS "Số hoá đơn", sum(thanh_tien) AS "Thành tiền",
                   round(100.0 * sum(thanh_tien) / nullif(sum(sum(thanh_tien)) OVER (), 0), 1) AS "Tỷ lệ %"
            FROM report.dong_hoa_don WHERE ky BETWEEN @tu_ky AND @den_ky
            GROUP BY loai_phi ORDER BY 3 DESC
            """, ChartKind.Pie, "Thành tiền"),

        R("cong-no-theo-tuoi", "Phí & hoá đơn", "Công nợ theo tuổi nợ", "Số tiền còn nợ của từng căn chia theo số ngày quá hạn.", P.BillingView, """
            SELECT ma_can AS "Căn hộ", toa AS "Toà", count(*) AS "Số hoá đơn",
                   sum(con_lai) FILTER (WHERE so_ngay_qua_han = 0) AS "Nợ chưa đến hạn",
                   sum(con_lai) FILTER (WHERE so_ngay_qua_han BETWEEN 1 AND 30) AS "Nợ quá hạn 1–30 ngày",
                   sum(con_lai) FILTER (WHERE so_ngay_qua_han BETWEEN 31 AND 60) AS "Nợ quá hạn 31–60 ngày",
                   sum(con_lai) FILTER (WHERE so_ngay_qua_han BETWEEN 61 AND 90) AS "Nợ quá hạn 61–90 ngày",
                   sum(con_lai) FILTER (WHERE so_ngay_qua_han > 90) AS "Nợ quá hạn trên 90 ngày",
                   sum(con_lai) AS "Tổng nợ"
            FROM report.hoa_don WHERE da_phat_hanh AND con_lai > 0
            GROUP BY ma_can, toa ORDER BY "Tổng nợ" DESC
            """),

        R("tong-hop-tuoi-no", "Phí & hoá đơn", "Tổng hợp tuổi nợ", "Tổng công nợ toàn dự án theo nhóm số ngày quá hạn.", P.BillingView, """
            SELECT nhom AS "Nhóm tuổi nợ", count(DISTINCT ma_can) AS "Số căn", sum(con_lai) AS "Số tiền nợ"
            FROM (SELECT ma_can, con_lai, CASE WHEN so_ngay_qua_han = 0 THEN 'Chưa đến hạn' WHEN so_ngay_qua_han <= 30 THEN '1–30 ngày'
                         WHEN so_ngay_qua_han <= 60 THEN '31–60 ngày' WHEN so_ngay_qua_han <= 90 THEN '61–90 ngày' ELSE 'Trên 90 ngày' END AS nhom,
                         CASE WHEN so_ngay_qua_han = 0 THEN 0 WHEN so_ngay_qua_han <= 30 THEN 1 WHEN so_ngay_qua_han <= 60 THEN 2 WHEN so_ngay_qua_han <= 90 THEN 3 ELSE 4 END AS thu_tu
                  FROM report.hoa_don WHERE da_phat_hanh AND con_lai > 0) x
            GROUP BY nhom, thu_tu ORDER BY thu_tu
            """, ChartKind.Bar, "Số tiền nợ"),

        R("thu-tien-theo-ngay", "Phí & hoá đơn", "Thu tiền theo ngày", "Số tiền đã xác nhận thu theo ngày và hình thức thanh toán.", P.BillingView, """
            SELECT ngay_thanh_toan AS "Ngày",
                   sum(so_tien) FILTER (WHERE hinh_thuc = 'Chuyển khoản') AS "Chuyển khoản",
                   sum(so_tien) FILTER (WHERE hinh_thuc = 'Tiền mặt') AS "Tiền mặt",
                   sum(so_tien) FILTER (WHERE hinh_thuc = 'Thẻ') AS "Thẻ",
                   sum(so_tien) AS "Tổng thu", count(*) AS "Số khoản"
            FROM report.thanh_toan WHERE trang_thai = 'Đã xác nhận' AND ngay_thanh_toan BETWEEN @tu_ngay AND @den_ngay
            GROUP BY ngay_thanh_toan ORDER BY ngay_thanh_toan
            """, ChartKind.Bar, "Chuyển khoản", "Tiền mặt"),

        R("tieu-thu-nuoc", "Phí & hoá đơn", "Tiêu thụ nước theo kỳ và toà", "Tổng và bình quân m³ nước mỗi căn theo kỳ, từng toà.", P.BillingView, """
            SELECT report.ten_ky(ky) AS "Kỳ", toa AS "Toà", count(*) AS "Số căn ghi", sum(tieu_thu) AS "Tổng m³", round(avg(tieu_thu), 1) AS "Bình quân m³/căn"
            FROM report.chi_so WHERE loai = 'Nước' AND ky BETWEEN @tu_ky AND @den_ky
            GROUP BY ky, toa ORDER BY ky, toa
            """),

        // ---------------- Cư dân ----------------
        R("tinh-trang-can-ho", "Cư dân & căn hộ", "Tình trạng căn hộ theo toà", "Số căn đang ở, cho thuê, trống và tỷ lệ lấp đầy từng toà.", P.ResidentView, """
            SELECT toa AS "Toà", count(*) AS "Tổng căn", sum(dien_tich) AS "Diện tích m²",
                   count(*) FILTER (WHERE trang_thai = 'Đang ở') AS "Đang ở", count(*) FILTER (WHERE trang_thai = 'Cho thuê') AS "Cho thuê",
                   count(*) FILTER (WHERE trang_thai = 'Trống') AS "Trống",
                   round(100.0 * count(*) FILTER (WHERE trang_thai IN ('Đang ở', 'Cho thuê')) / count(*), 1) AS "Tỷ lệ lấp đầy %"
            FROM report.can_ho GROUP BY toa ORDER BY toa
            """, ChartKind.Bar, "Đang ở", "Cho thuê", "Trống"),

        R("nhan-khau-theo-can", "Cư dân & căn hộ", "Danh sách nhân khẩu theo căn", "Cư dân đang ở từng căn: vai trò, chủ hộ, đăng ký cư trú, tài khoản app.", P.ResidentView, """
            SELECT ma_can AS "Căn hộ", toa AS "Toà", ho_ten AS "Họ tên", vai_tro AS "Vai trò", chu_ho AS "Chủ hộ", dien_thoai AS "Điện thoại",
                   nam_sinh AS "Năm sinh", da_dang_ky_cu_tru AS "Đã đăng ký cư trú", co_tai_khoan_app AS "Có app"
            FROM report.cu_dan ORDER BY ma_can, chu_ho DESC, ho_ten
            """),

        R("phuong-tien-theo-loai", "Cư dân & căn hộ", "Thống kê phương tiện", "Số xe đang gửi theo loại xe và toà.", P.ResidentView, """
            SELECT toa AS "Toà", count(*) FILTER (WHERE loai_xe = 'Xe máy') AS "Xe máy", count(*) FILTER (WHERE loai_xe = 'Ô tô') AS "Ô tô",
                   count(*) FILTER (WHERE loai_xe = 'Xe điện') AS "Xe điện", count(*) FILTER (WHERE loai_xe = 'Xe đạp') AS "Xe đạp", count(*) AS "Tổng"
            FROM report.phuong_tien WHERE trang_thai = 'Đang gửi' GROUP BY toa ORDER BY toa
            """, ChartKind.Bar, "Xe máy", "Ô tô"),

        // ---------------- Phản ánh ----------------
        R("phan-anh-theo-loai", "Phản ánh", "Phản ánh theo loại và trạng thái", "Số phản ánh tiếp nhận trong khoảng ngày, theo loại và trạng thái.", P.TicketView, """
            SELECT coalesce(loai, 'Chưa phân loại') AS "Loại", count(*) AS "Tổng",
                   count(*) FILTER (WHERE trang_thai IN ('Mới', 'Đã phân công', 'Đang xử lý')) AS "Đang mở",
                   count(*) FILTER (WHERE trang_thai IN ('Đã xử lý', 'Đã đóng')) AS "Đã xử lý",
                   count(*) FILTER (WHERE trang_thai = 'Từ chối') AS "Từ chối",
                   round(avg(danh_gia), 1) AS "Đánh giá TB"
            FROM report.phan_anh WHERE tiep_nhan_luc::date BETWEEN @tu_ngay AND @den_ngay
            GROUP BY 1 ORDER BY 2 DESC
            """, ChartKind.Bar, "Đang mở", "Đã xử lý"),

        R("hieu-suat-xu-ly", "Phản ánh", "Hiệu suất xử lý theo nhân viên", "Số phản ánh xử lý, thời gian xử lý trung bình, tỷ lệ đúng hạn và điểm đánh giá.", P.TicketManage, """
            SELECT coalesce(nguoi_xu_ly, '(chưa phân công)') AS "Nhân viên", count(*) AS "Được giao",
                   count(*) FILTER (WHERE xu_ly_xong_luc IS NOT NULL) AS "Đã xử lý",
                   round(avg(so_gio_xu_ly), 1) AS "Giờ xử lý TB",
                   round(100.0 * count(*) FILTER (WHERE dung_han) / nullif(count(*) FILTER (WHERE dung_han IS NOT NULL), 0), 1) AS "Đúng hạn %",
                   round(avg(danh_gia), 2) AS "Đánh giá TB"
            FROM report.phan_anh WHERE tiep_nhan_luc::date BETWEEN @tu_ngay AND @den_ngay
            GROUP BY 1 ORDER BY 3 DESC
            """),

        R("phan-anh-qua-han", "Phản ánh", "Phản ánh đang quá hạn", "Phản ánh chưa xử lý xong đã quá hạn SLA.", P.TicketView, """
            SELECT ma AS "Mã", tieu_de AS "Nội dung", loai AS "Loại", uu_tien AS "Ưu tiên", ma_can AS "Căn hộ", nguoi_xu_ly AS "Người xử lý",
                   tiep_nhan_luc AS "Tiếp nhận", han_xu_ly AS "Hạn xử lý"
            FROM report.phan_anh WHERE dang_qua_han ORDER BY han_xu_ly
            """),

        // ---------------- Tiện ích, an ninh, thông báo ----------------
        R("su-dung-tien-ich", "Tiện ích & an ninh", "Sử dụng tiện ích", "Số lượt, số giờ và doanh thu từng tiện ích (lượt đã duyệt).", P.AmenityManage, """
            SELECT tien_ich AS "Tiện ích", count(*) AS "Số lượt", sum(so_gio) AS "Số giờ", sum(so_khach) AS "Số khách", sum(phi) AS "Doanh thu",
                   count(DISTINCT ma_can) AS "Số căn sử dụng"
            FROM report.dat_tien_ich WHERE trang_thai = 'Đã duyệt' AND bat_dau::date BETWEEN @tu_ngay AND @den_ngay
            GROUP BY tien_ich ORDER BY 2 DESC
            """, ChartKind.Bar, "Số lượt"),

        R("khach-theo-ngay", "Tiện ích & an ninh", "Khách ra vào theo ngày", "Số lượt khách, khách vãng lai và số người theo ngày.", P.SecurityDesk, """
            SELECT ngay AS "Ngày", count(*) AS "Lượt khách", count(*) FILTER (WHERE vang_lai) AS "Vãng lai", sum(so_nguoi) AS "Số người",
                   count(*) FILTER (WHERE trang_thai = 'Đã huỷ') AS "Huỷ"
            FROM report.khach WHERE ngay BETWEEN @tu_ngay AND @den_ngay
            GROUP BY ngay ORDER BY ngay
            """, ChartKind.Line, "Lượt khách", "Vãng lai"),

        R("buu-pham-ton", "Tiện ích & an ninh", "Bưu phẩm đang giữ", "Bưu phẩm cư dân chưa nhận, lâu nhất lên đầu.", P.SecurityDesk, """
            SELECT ma_can AS "Căn hộ", toa AS "Toà", don_vi_van_chuyen AS "Đơn vị vận chuyển", ma_van_don AS "Mã vận đơn", ke AS "Kệ",
                   nhan_luc AS "Nhận lúc", so_gio_luu AS "Số giờ lưu"
            FROM report.buu_pham WHERE trang_thai = 'Đang giữ' ORDER BY nhan_luc
            """),

        R("tiep-can-thong-bao", "Tiện ích & an ninh", "Mức độ tiếp cận thông báo", "Tỷ lệ tài khoản cư dân đã đọc / xác nhận từng thông báo.", P.NoticeManage, """
            SELECT tieu_de AS "Thông báo", loai AS "Loại", dang_luc AS "Đăng lúc", pham_vi AS "Phạm vi", so_tai_khoan_nhan AS "Tài khoản nhận",
                   so_luot_doc AS "Đã đọc", round(100.0 * so_luot_doc / nullif(so_tai_khoan_nhan, 0), 1) AS "Tỷ lệ đọc %",
                   CASE WHEN yeu_cau_xac_nhan THEN so_xac_nhan END AS "Đã xác nhận"
            FROM report.thong_bao WHERE trang_thai <> 'Nháp' ORDER BY dang_luc DESC
            """),

        // ---------------- Vận hành ----------------
        R("chi-phi-bao-tri", "Vận hành", "Chi phí bảo trì theo nhóm thiết bị", "Số lần bảo trì / sửa chữa và chi phí theo nhóm thiết bị trong khoảng ngày.", P.OpsManage, """
            SELECT coalesce(nhom, 'Khác') AS "Nhóm thiết bị", count(*) AS "Số lần", count(*) FILTER (WHERE loai = 'Sửa chữa') AS "Sửa chữa",
                   sum(chi_phi) AS "Chi phí", sum(chi_phi) FILTER (WHERE loai = 'Sửa chữa') AS "Chi phí sửa chữa"
            FROM report.bao_tri WHERE ngay BETWEEN @tu_ngay AND @den_ngay
            GROUP BY 1 ORDER BY "Chi phí" DESC
            """, ChartKind.Pie, "Chi phí"),

        R("chi-phi-bao-tri-theo-thang", "Vận hành", "Chi phí bảo trì theo tháng", "Tổng chi phí bảo trì từng tháng.", P.OpsManage, """
            SELECT to_char(ngay, 'MM/YYYY') AS "Tháng", count(*) AS "Số lần", sum(chi_phi) AS "Chi phí"
            FROM report.bao_tri WHERE ngay BETWEEN @tu_ngay AND @den_ngay
            GROUP BY date_trunc('month', ngay), 1 ORDER BY date_trunc('month', ngay)
            """, ChartKind.Line, "Chi phí"),

        R("bao-tri-den-han", "Vận hành", "Kế hoạch bảo trì đến hạn", "Công việc bảo trì quá hạn hoặc đến hạn trong 14 ngày tới.", P.OpsManage, """
            SELECT ma_thiet_bi AS "Mã", ten_thiet_bi AS "Thiết bị", toa AS "Toà", cong_viec AS "Công việc", han_tiep_theo AS "Hạn",
                   CASE WHEN so_ngay_con_lai < 0 THEN 'Quá hạn ' || -so_ngay_con_lai || ' ngày' ELSE 'Còn ' || so_ngay_con_lai || ' ngày' END AS "Tình trạng"
            FROM report.ke_hoach_bao_tri WHERE dang_ap_dung AND so_ngay_con_lai <= 14 ORDER BY han_tiep_theo
            """),
    ];
}
