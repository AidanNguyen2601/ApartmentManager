namespace ApartmentManager.Modules.Reports;

/// <summary>
/// SQL tạo schema <c>report</c>: các view dữ liệu đã lọc theo dự án / toà của phiên chạy báo cáo,
/// che dữ liệu nhạy cảm (không có mật khẩu, CCCD), tên cột tiếng Việt không dấu, giá trị trạng thái bằng chữ.
/// Chỉ tài khoản báo cáo (chỉ đọc) được SELECT các view này. Dùng trong migration.
/// </summary>
public static class ReportViewsSql
{
    private const string Tz = "'Asia/Ho_Chi_Minh'";
    private const string ProjectFilter = "report.ctx_project()";
    private static string BuildingOk(string col) => $"(report.ctx_buildings() IS NULL OR {col} = ANY(report.ctx_buildings()))";

    // ĐỪNG SỬA các hằng V1: migration Reporting đã dùng. Muốn đổi view → thêm ViewsV2 (CREATE OR REPLACE) và một migration mới.
    public const string FunctionsV1 = """
        CREATE SCHEMA IF NOT EXISTS report;

        -- Ngữ cảnh phiên chạy báo cáo: bảng tạm pg_temp.report_ctx do bộ máy báo cáo tạo trong giao dịch.
        CREATE OR REPLACE FUNCTION report.ctx_project() RETURNS uuid LANGUAGE plpgsql STABLE AS $$
        BEGIN
            RETURN (SELECT project_id FROM pg_temp.report_ctx LIMIT 1);
        EXCEPTION WHEN undefined_table THEN RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION report.ctx_buildings() RETURNS uuid[] LANGUAGE plpgsql STABLE AS $$
        BEGIN
            RETURN (SELECT buildings FROM pg_temp.report_ctx LIMIT 1);
        EXCEPTION WHEN undefined_table THEN RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION report.ten_ky(p integer) RETURNS text LANGUAGE sql IMMUTABLE AS
        $$ SELECT lpad((p % 100)::text, 2, '0') || '/' || (p / 100)::text $$;
        """;

    public static string ViewsV1 => $"""
        CREATE OR REPLACE VIEW report.can_ho AS
        SELECT a.id, a.code AS ma_can, b.name AS toa, a.floor AS tang, a.area AS dien_tich,
               CASE a.type WHEN 0 THEN 'Căn hộ' WHEN 1 THEN 'Duplex' WHEN 2 THEN 'Penthouse' WHEN 3 THEN 'Shophouse' ELSE 'Văn phòng' END AS loai,
               CASE a.status WHEN 0 THEN 'Trống' WHEN 1 THEN 'Đang ở' WHEN 2 THEN 'Cho thuê' ELSE 'Đang sửa chữa' END AS trang_thai,
               a.handover_date AS ngay_ban_giao, a.building_id
        FROM core.apartments a JOIN core.buildings b ON b.id = a.building_id
        WHERE a.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.cu_dan AS
        SELECT a.code AS ma_can, b.name AS toa, r.full_name AS ho_ten, r.phone AS dien_thoai, r.email,
               CASE r.gender WHEN 1 THEN 'Nam' WHEN 2 THEN 'Nữ' ELSE '' END AS gioi_tinh,
               extract(year FROM r.date_of_birth)::int AS nam_sinh,
               CASE m.role WHEN 0 THEN 'Chủ sở hữu' WHEN 1 THEN 'Người nhà' WHEN 2 THEN 'Người thuê' ELSE 'Khác' END AS vai_tro,
               m.is_householder AS chu_ho, m.move_in_date AS ngay_vao, m.residence_registered AS da_dang_ky_cu_tru,
               (r.user_id IS NOT NULL) AS co_tai_khoan_app
        FROM resident.apartment_members m
        JOIN resident.residents r ON r.id = m.resident_id
        JOIN core.apartments a ON a.id = m.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE m.move_out_date IS NULL AND a.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.phuong_tien AS
        SELECT a.code AS ma_can, b.name AS toa,
               CASE v.type WHEN 0 THEN 'Xe đạp' WHEN 1 THEN 'Xe máy' WHEN 2 THEN 'Xe điện' ELSE 'Ô tô' END AS loai_xe,
               v.plate AS bien_so, v.brand AS hang, v.color AS mau, v.card_no AS so_the,
               CASE v.status WHEN 0 THEN 'Đang gửi' WHEN 1 THEN 'Tạm ngưng' ELSE 'Đã huỷ' END AS trang_thai, v.start_date AS tu_ngay
        FROM resident.vehicles v JOIN core.apartments a ON a.id = v.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE v.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.hoa_don AS
        SELECT i.code AS ma_hoa_don, i.period AS ky, report.ten_ky(i.period) AS ten_ky, a.code AS ma_can, b.name AS toa,
               i.total AS tong_tien, i.paid AS da_thu, CASE WHEN i.status = 3 THEN 0 ELSE greatest(i.total - i.paid, 0) END AS con_lai,
               CASE i.status WHEN 0 THEN 'Chưa thanh toán' WHEN 1 THEN 'Thanh toán một phần' WHEN 2 THEN 'Đã thanh toán' ELSE 'Đã huỷ' END AS trang_thai,
               i.due_date AS han_thanh_toan, i.is_published AS da_phat_hanh,
               CASE WHEN i.status IN (0, 1) AND i.is_published AND i.due_date < (now() AT TIME ZONE {Tz})::date
                    THEN (now() AT TIME ZONE {Tz})::date - i.due_date ELSE 0 END AS so_ngay_qua_han
        FROM billing.invoices i JOIN core.apartments a ON a.id = i.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE i.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.dong_hoa_don AS
        SELECT i.code AS ma_hoa_don, i.period AS ky, a.code AS ma_can, b.name AS toa, l.fee_code AS ma_phi,
               CASE WHEN l.fee_code = 'MANAGEMENT' THEN 'Phí quản lý' WHEN l.fee_code = 'WATER' THEN 'Nước' WHEN l.fee_code = 'ELECTRICITY' THEN 'Điện'
                    WHEN l.fee_code LIKE 'PARKING%' THEN 'Gửi xe' WHEN l.fee_code LIKE 'AMENITY%' THEN 'Tiện ích' ELSE 'Khác' END AS loai_phi,
               l.description AS noi_dung, l.quantity AS so_luong, l.unit_price AS don_gia, l.amount AS thanh_tien
        FROM billing.invoice_lines l JOIN billing.invoices i ON i.id = l.invoice_id
        JOIN core.apartments a ON a.id = i.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE i.status <> 3 AND i.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.thanh_toan AS
        SELECT i.code AS ma_hoa_don, i.period AS ky, a.code AS ma_can, b.name AS toa, p.amount AS so_tien,
               CASE p.method WHEN 0 THEN 'Chuyển khoản' WHEN 1 THEN 'Tiền mặt' ELSE 'Thẻ' END AS hinh_thuc,
               CASE p.status WHEN 0 THEN 'Chờ xác nhận' WHEN 1 THEN 'Đã xác nhận' ELSE 'Từ chối' END AS trang_thai,
               p.paid_date AS ngay_thanh_toan, p.reference AS ma_giao_dich, (p.confirmed_at AT TIME ZONE {Tz}) AS xac_nhan_luc
        FROM billing.payments p JOIN billing.invoices i ON i.id = p.invoice_id
        JOIN core.apartments a ON a.id = i.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE p.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.chi_so AS
        SELECT r.period AS ky, a.code AS ma_can, b.name AS toa, CASE r.kind WHEN 0 THEN 'Nước' ELSE 'Điện' END AS loai,
               r.previous_index AS chi_so_cu, r.current_index AS chi_so_moi,
               CASE WHEN r.meter_replaced THEN r.current_index ELSE greatest(r.current_index - r.previous_index, 0) END AS tieu_thu
        FROM billing.meter_readings r JOIN core.apartments a ON a.id = r.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE r.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.phan_anh AS
        SELECT t.code AS ma, t.title AS tieu_de, c.name AS loai,
               CASE t.priority WHEN 0 THEN 'Thấp' WHEN 1 THEN 'Bình thường' WHEN 2 THEN 'Cao' ELSE 'Khẩn cấp' END AS uu_tien,
               CASE t.status WHEN 0 THEN 'Mới' WHEN 1 THEN 'Đã phân công' WHEN 2 THEN 'Đang xử lý' WHEN 3 THEN 'Đã xử lý' WHEN 4 THEN 'Đã đóng' ELSE 'Từ chối' END AS trang_thai,
               CASE t.channel WHEN 0 THEN 'App' WHEN 1 THEN 'Hotline' WHEN 2 THEN 'Quầy' ELSE 'Nội bộ' END AS kenh,
               a.code AS ma_can, coalesce(b.name, 'Khu vực chung') AS toa, u.full_name AS nguoi_xu_ly,
               (t.created_at AT TIME ZONE {Tz}) AS tiep_nhan_luc, (t.due_at AT TIME ZONE {Tz}) AS han_xu_ly,
               (t.resolved_at AT TIME ZONE {Tz}) AS xu_ly_xong_luc,
               round((extract(epoch FROM (t.resolved_at - t.created_at)) / 3600)::numeric, 1) AS so_gio_xu_ly,
               CASE WHEN t.resolved_at IS NULL THEN NULL ELSE t.resolved_at <= t.due_at END AS dung_han,
               (t.status IN (0, 1, 2) AND t.due_at < now()) AS dang_qua_han, t.rating AS danh_gia
        FROM helpdesk.tickets t
        LEFT JOIN catalog.items c ON c.id = t.category_id
        LEFT JOIN core.apartments a ON a.id = t.apartment_id LEFT JOIN core.buildings b ON b.id = a.building_id
        LEFT JOIN core.users u ON u.id = t.assignee_id
        WHERE t.project_id = {ProjectFilter} AND (t.apartment_id IS NULL OR {BuildingOk("a.building_id")});

        CREATE OR REPLACE VIEW report.dat_tien_ich AS
        SELECT am.name AS tien_ich, a.code AS ma_can, b.name AS toa, (bk.start_at AT TIME ZONE {Tz}) AS bat_dau, (bk.end_at AT TIME ZONE {Tz}) AS ket_thuc,
               round((extract(epoch FROM (bk.end_at - bk.start_at)) / 3600)::numeric, 1) AS so_gio, bk.guests AS so_khach, bk.fee AS phi,
               CASE bk.status WHEN 0 THEN 'Chờ duyệt' WHEN 1 THEN 'Đã duyệt' WHEN 2 THEN 'Từ chối' ELSE 'Đã huỷ' END AS trang_thai
        FROM amenity.bookings bk JOIN amenity.amenities am ON am.id = bk.amenity_id
        JOIN core.apartments a ON a.id = bk.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE bk.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.khach AS
        SELECT v.visit_date AS ngay, v.visitor_name AS ten_khach, a.code AS ma_can, b.name AS toa, v.group_size AS so_nguoi, c.name AS muc_dich,
               v.is_walk_in AS vang_lai, v.vehicle_plate AS bien_so_xe,
               CASE v.status WHEN 0 THEN 'Đã đăng ký' WHEN 1 THEN 'Đang trong toà' WHEN 2 THEN 'Đã ra' WHEN 3 THEN 'Đã huỷ' ELSE 'Hết hạn' END AS trang_thai,
               (v.check_in_at AT TIME ZONE {Tz}) AS vao_luc, (v.check_out_at AT TIME ZONE {Tz}) AS ra_luc
        FROM security.visits v JOIN core.apartments a ON a.id = v.apartment_id JOIN core.buildings b ON b.id = a.building_id
        LEFT JOIN catalog.items c ON c.id = v.purpose_id
        WHERE v.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.buu_pham AS
        SELECT a.code AS ma_can, b.name AS toa, p.carrier AS don_vi_van_chuyen, p.tracking_no AS ma_van_don, p.shelf AS ke,
               (p.received_at AT TIME ZONE {Tz}) AS nhan_luc,
               CASE p.status WHEN 0 THEN 'Đang giữ' WHEN 1 THEN 'Đã giao' ELSE 'Đã hoàn' END AS trang_thai,
               (p.picked_up_at AT TIME ZONE {Tz}) AS giao_luc,
               round((extract(epoch FROM (coalesce(p.picked_up_at, now()) - p.received_at)) / 3600)::numeric, 1) AS so_gio_luu
        FROM security.parcels p JOIN core.apartments a ON a.id = p.apartment_id JOIN core.buildings b ON b.id = a.building_id
        WHERE p.project_id = {ProjectFilter} AND {BuildingOk("a.building_id")};

        CREATE OR REPLACE VIEW report.thong_bao AS
        SELECT n.title AS tieu_de, c.name AS loai,
               CASE n.status WHEN 0 THEN 'Nháp' WHEN 1 THEN 'Đã đăng' ELSE 'Lưu trữ' END AS trang_thai,
               (n.published_at AT TIME ZONE {Tz}) AS dang_luc, n.require_ack AS yeu_cau_xac_nhan,
               CASE WHEN cardinality(n.building_ids) = 0 THEN 'Toàn dự án' ELSE cardinality(n.building_ids) || ' toà' END AS pham_vi,
               (SELECT count(DISTINCT r.user_id) FROM resident.apartment_members m JOIN resident.residents r ON r.id = m.resident_id
                  JOIN core.apartments a ON a.id = m.apartment_id
                 WHERE r.user_id IS NOT NULL AND m.move_out_date IS NULL AND a.project_id = n.project_id
                   AND (cardinality(n.building_ids) = 0 OR a.building_id = ANY(n.building_ids))) AS so_tai_khoan_nhan,
               (SELECT count(*) FROM notice.notice_reads x WHERE x.notice_id = n.id) AS so_luot_doc,
               (SELECT count(*) FROM notice.notice_reads x WHERE x.notice_id = n.id AND x.acknowledged_at IS NOT NULL) AS so_xac_nhan
        FROM notice.notices n LEFT JOIN catalog.items c ON c.id = n.category_id
        WHERE n.project_id = {ProjectFilter};

        CREATE OR REPLACE VIEW report.thiet_bi AS
        SELECT s.code AS ma, s.name AS ten, c.name AS nhom, coalesce(b.name, 'Khu vực chung') AS toa, s.location AS vi_tri,
               CASE s.status WHEN 0 THEN 'Đang hoạt động' WHEN 1 THEN 'Đang bảo trì' WHEN 2 THEN 'Hỏng' ELSE 'Ngừng sử dụng' END AS trang_thai,
               s.installed_on AS ngay_lap_dat, s.warranty_until AS bao_hanh_den, pt.name AS nha_cung_cap
        FROM ops.assets s LEFT JOIN catalog.items c ON c.id = s.category_id LEFT JOIN core.buildings b ON b.id = s.building_id
        LEFT JOIN catalog.partners pt ON pt.id = s.vendor_id
        WHERE s.project_id = {ProjectFilter} AND (s.building_id IS NULL OR {BuildingOk("s.building_id")});

        CREATE OR REPLACE VIEW report.bao_tri AS
        SELECT s.code AS ma_thiet_bi, s.name AS ten_thiet_bi, c.name AS nhom, coalesce(b.name, 'Khu vực chung') AS toa,
               l.performed_on AS ngay, l.kind AS loai, l.content AS noi_dung, l.performed_by AS nguoi_thuc_hien, l.cost AS chi_phi, l.result AS ket_qua
        FROM ops.maintenance_logs l JOIN ops.assets s ON s.id = l.asset_id
        LEFT JOIN catalog.items c ON c.id = s.category_id LEFT JOIN core.buildings b ON b.id = s.building_id
        WHERE s.project_id = {ProjectFilter} AND (s.building_id IS NULL OR {BuildingOk("s.building_id")});

        CREATE OR REPLACE VIEW report.ke_hoach_bao_tri AS
        SELECT s.code AS ma_thiet_bi, s.name AS ten_thiet_bi, coalesce(b.name, 'Khu vực chung') AS toa, p.title AS cong_viec,
               p.interval_days AS chu_ky_ngay, p.next_due_on AS han_tiep_theo, p.is_active AS dang_ap_dung,
               p.next_due_on - (now() AT TIME ZONE {Tz})::date AS so_ngay_con_lai
        FROM ops.maintenance_plans p JOIN ops.assets s ON s.id = p.asset_id LEFT JOIN core.buildings b ON b.id = s.building_id
        WHERE s.project_id = {ProjectFilter} AND (s.building_id IS NULL OR {BuildingOk("s.building_id")});
        """;

    public const string Drop = """
        DROP SCHEMA IF EXISTS report CASCADE;
        """;

    /// <summary>Mô tả các view cho màn hình thiết kế báo cáo (tên view → mô tả).</summary>
    public static readonly IReadOnlyList<(string View, string Description)> Catalog =
    [
        ("can_ho", "Căn hộ: mã, toà, tầng, diện tích, loại, trạng thái"),
        ("cu_dan", "Cư dân đang ở theo căn (nhân khẩu), vai trò, chủ hộ"),
        ("phuong_tien", "Xe đăng ký gửi theo căn"),
        ("hoa_don", "Hoá đơn: kỳ, tổng tiền, đã thu, còn lại, trạng thái, số ngày quá hạn"),
        ("dong_hoa_don", "Dòng hoá đơn theo loại phí (phí quản lý, nước, gửi xe, tiện ích...)"),
        ("thanh_toan", "Khoản thanh toán: số tiền, hình thức, trạng thái, ngày"),
        ("chi_so", "Chỉ số điện / nước theo kỳ và tiêu thụ"),
        ("phan_anh", "Phản ánh: loại, ưu tiên, trạng thái, người xử lý, thời gian xử lý, đúng hạn, đánh giá"),
        ("dat_tien_ich", "Lượt đặt tiện ích: thời gian, số giờ, phí, trạng thái"),
        ("khach", "Khách ra vào: ngày, căn, mục đích, giờ vào / ra"),
        ("buu_pham", "Bưu phẩm: nhận lúc, giao lúc, số giờ lưu"),
        ("thong_bao", "Thông báo cư dân: số tài khoản nhận, lượt đọc, xác nhận"),
        ("thiet_bi", "Thiết bị: nhóm, vị trí, trạng thái, bảo hành"),
        ("bao_tri", "Nhật ký bảo trì: ngày, loại, chi phí, kết quả"),
        ("ke_hoach_bao_tri", "Kế hoạch bảo trì: chu kỳ, hạn tiếp theo, số ngày còn lại"),
    ];
}
