using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Operations;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using P = ApartmentManager.SharedKernel.Permissions;

namespace ApartmentManager.Infrastructure.Persistence;

public sealed partial class DataSeeder
{
    private const string LegacyPermSplitMarker = "upgrade.permissions.v2";
    private const string SplitMarkerPrefix = "upgrade.split.";
    private static readonly string[] LegacySplitCodes = [P.CatalogManage, P.ResidentDelete, P.BillingIssue, P.AmenityApprove, P.NoticePublish];
    private const string DemoTopUpMarker = "demo.topup.v2";

    private static Task<bool> IsMarkedAsync(AppDbContext db, string key, CancellationToken ct) =>
        db.Set<SystemSetting>().AnyAsync(s => s.Key == key, ct);

    private static async Task MarkAsync(AppDbContext db, string key, CancellationToken ct)
    {
        if (await IsMarkedAsync(db, key, ct)) return;
        db.Add(new SystemSetting { Key = key, Value = DateTime.UtcNow.ToString("O") });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Nâng cấp quyền khi cài bản mới: vai trò Quản trị luôn đủ mọi quyền; mỗi quyền mới tách ra từ quyền cũ
    /// (<see cref="P.SplitFrom"/>) được cấp một lần cho vai trò đang có quyền cũ, để không ai mất chức năng đang dùng.
    /// </summary>
    private async Task UpgradePermissionsAsync(AppDbContext db, CancellationToken ct)
    {
        var roles = await db.Set<AppRole>().ToListAsync(ct);
        var all = P.All.Select(p => p.Code).ToList();
        foreach (var admin in roles.Where(r => r.Code == "ADMIN"))
            if (all.Except(admin.Permissions).Any()) admin.Permissions = [.. all];

        var done = (await db.Set<SystemSetting>().Where(s => s.Key.StartsWith(SplitMarkerPrefix)).Select(s => s.Key).ToListAsync(ct)).ToHashSet();
        // Bản cài trước dùng một dấu chung cho các quyền tách ở đợt 2
        if (await IsMarkedAsync(db, LegacyPermSplitMarker, ct))
            foreach (var code in LegacySplitCodes) done.Add(SplitMarkerPrefix + code);
        foreach (var (child, parent) in P.SplitFrom)
        {
            if (done.Contains(SplitMarkerPrefix + child)) continue;
            foreach (var r in roles.Where(r => r.Permissions.Contains(parent) && !r.Permissions.Contains(child)))
                r.Permissions = [.. r.Permissions, child];
            db.Add(new SystemSetting { Key = SplitMarkerPrefix + child, Value = DateTime.UtcNow.ToString("O") });
            log.LogInformation("Nâng cấp phân quyền: cấp quyền mới {Child} cho vai trò đang có {Parent}.", child, parent);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Vai trò vừa tạo đã theo bộ quyền hiện tại: đánh dấu mọi quyền tách là đã áp dụng.</summary>
    private static async Task MarkAllSplitsAsync(AppDbContext db, CancellationToken ct)
    {
        foreach (var child in P.SplitFrom.Keys) await MarkAsync(db, SplitMarkerPrefix + child, ct);
    }


    /// <summary>
    /// Bổ sung dữ liệu mẫu cho đủ mọi phân hệ (chạy một lần, chỉ khi bật Seed:Demo và có 2 dự án mẫu):
    /// 6 kỳ phí, phản ánh có trao đổi, đặt tiện ích, khách, bưu phẩm, thông báo có lượt đọc, thiết bị & nhật ký bảo trì,
    /// nhân viên minh hoạ phân quyền riêng và giới hạn theo toà.
    /// </summary>
    private async Task TopUpDemoAsync(AppDbContext db, CancellationToken ct)
    {
        if (await IsMarkedAsync(db, DemoTopUpMarker, ct)) return;
        var srr = await db.Set<Project>().FirstOrDefaultAsync(p => p.Code == "SRR", ct);
        var gpk = await db.Set<Project>().FirstOrDefaultAsync(p => p.Code == "GPK", ct);
        if (srr is null || gpk is null) { await MarkAsync(db, DemoTopUpMarker, ct); return; }

        log.LogInformation("Bổ sung dữ liệu mẫu đầy đủ các phân hệ...");
        var rnd = new Random(20261227);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var nowUtc = DateTime.UtcNow;
        var projects = new[] { srr, gpk };
        T Pick<T>(IReadOnlyList<T> list) => list[rnd.Next(list.Count)];
        DateTime Vn(DateOnly d, int hour, int minute = 0) => VnTime.ToUtc(d, new TimeOnly(hour, minute));

        var buildings = await db.Set<Building>().Where(b => b.ProjectId == srr.Id || b.ProjectId == gpk.Id).ToListAsync(ct);
        var bA = buildings.First(b => b.ProjectId == srr.Id && b.Code == "A");
        var bB = buildings.First(b => b.ProjectId == srr.Id && b.Code == "B");
        var apartments = await db.Set<Apartment>().Where(a => a.ProjectId == srr.Id || a.ProjectId == gpk.Id).OrderBy(a => a.Code).ToListAsync(ct);
        var members = await db.Set<ApartmentMember>().Include(m => m.Resident).Where(m => m.MoveOutDate == null && m.Resident!.ProjectId != Guid.Empty).ToListAsync(ct);
        var occupied = apartments.Where(a => members.Any(m => m.ApartmentId == a.Id)).ToList();
        List<Apartment> Occ(Project p) => occupied.Where(a => a.ProjectId == p.Id).ToList();
        Resident? Householder(Guid aptId) => members.Where(m => m.ApartmentId == aptId).OrderByDescending(m => m.IsHouseholder).Select(m => m.Resident).FirstOrDefault();
        var staff = await db.Set<AppUser>().Where(u => u.Kind == UserKind.Staff).ToDictionaryAsync(u => u.UserName, ct);
        var roles = await db.Set<AppRole>().ToDictionaryAsync(r => r.Code, ct);

        // ---------- 1. Vai trò mẫu theo quyền chi tiết + nhân viên minh hoạ phân quyền ----------
        if (roles.TryGetValue("KETOAN", out var rKt) && rKt.IsSystem) rKt.Permissions = [.. rKt.Permissions.Where(x => x != P.BillingIssue)];
        if (roles.TryGetValue("CSKH", out var rCs) && rCs.IsSystem) rCs.Permissions = [.. rCs.Permissions.Where(x => x != P.NoticePublish)];
        var pwd = hasher.Hash(seed.Value.DemoPassword);
        var deptId = await db.Set<Department>().ToDictionaryAsync(d => d.Code, d => d.Id, ct);
        var posNv = await db.Set<Position>().Where(p => p.Code == "NV").Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        AppUser? NewStaff(string user, string name, string dept, string phone, string role, Project project, Building? onlyBuilding = null, string[]? extra = null, string[]? denied = null)
        {
            if (staff.ContainsKey(user) || !roles.ContainsKey(role)) return null;
            var u = new AppUser
            {
                UserName = user, FullName = name, Kind = UserKind.Staff, Phone = phone, Email = $"{user}@example.vn", PasswordHash = pwd, LastProjectId = project.Id,
                DepartmentId = deptId.TryGetValue(dept, out var d) ? d : null, PositionId = posNv, ExtraPermissions = [.. extra ?? []], DeniedPermissions = [.. denied ?? []]
            };
            u.Roles.Add(new UserRole { UserId = u.Id, RoleId = roles[role].Id });
            u.Projects.Add(new UserProject { UserId = u.Id, ProjectId = project.Id });
            if (onlyBuilding is not null) u.Buildings.Add(new UserBuilding { UserId = u.Id, BuildingId = onlyBuilding.Id });
            db.Add(u);
            staff[user] = u;
            return u;
        }
        NewStaff("baove2", "Trịnh Quốc Việt", "ANNINH", "0909100007", "BAOVE", srr, onlyBuilding: bB);
        NewStaff("truongca", "Mai Xuân Trường", "ANNINH", "0909100008", "BAOVE", srr, extra: [P.ResidentView]);
        NewStaff("thungan", "Đỗ Thị Kim Ngân", "KTOAN", "0909100009", "KETOAN", srr, denied: [P.BillingManage, P.MeterRecord]);
        NewStaff("cskh2", "Hồ Thị Mỹ Duyên", "BQL", "0909100010", "CSKH", gpk);
        NewStaff("kythuat3", "Lý Văn Phát", "KYTHUAT", "0909100011", "KYTHUAT", gpk);
        await db.SaveChangesAsync(ct);
        var ketoan = staff.GetValueOrDefault("ketoan");
        var techSrr = new[] { staff.GetValueOrDefault("kythuat"), staff.GetValueOrDefault("kythuat2") }.Where(u => u is not null).Cast<AppUser>().ToList();
        var techGpk = new[] { staff.GetValueOrDefault("kythuat3") }.Where(u => u is not null).Cast<AppUser>().ToList();
        var guards = new[] { staff.GetValueOrDefault("baove"), staff.GetValueOrDefault("baove2"), staff.GetValueOrDefault("truongca") }.Where(u => u is not null).Cast<AppUser>().ToList();

        // ---------- 2. Lịch sử thu phí: thêm 4 kỳ cũ (tổng 6 kỳ) ----------
        var schedules = await db.Set<FeeSchedule>().Where(s => s.ProjectId == srr.Id || s.ProjectId == gpk.Id).ToDictionaryAsync(s => s.ProjectId, ct);
        var vehicles = await db.Set<Vehicle>().Where(v => v.ProjectId == srr.Id || v.ProjectId == gpk.Id).ToListAsync(ct);
        var firstReading = await db.Set<MeterReading>().Where(r => r.Kind == MeterKind.Water && (r.ProjectId == srr.Id || r.ProjectId == gpk.Id))
            .GroupBy(r => r.ApartmentId).Select(g => new { g.Key, Period = g.Min(r => r.Period) }).ToListAsync(ct);
        var firstIdx = new Dictionary<Guid, decimal>();
        foreach (var f in firstReading)
            firstIdx[f.Key] = await db.Set<MeterReading>().Where(r => r.ApartmentId == f.Key && r.Kind == MeterKind.Water && r.Period == f.Period).Select(r => r.PreviousIndex).FirstAsync(ct);
        var earliest = await db.Set<BillingPeriod>().Where(b => b.ProjectId == srr.Id).MinAsync(b => (int?)b.Period, ct) ?? Period.Previous(Period.Of(today));
        var codeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        string Ref(string prefix, int per) => $"{prefix}{per % 10000:0000}{new string(Enumerable.Range(0, 6).Select(_ => codeChars[rnd.Next(codeChars.Length)]).ToArray())}";
        var olderPeriods = new List<int>();
        for (int per = Period.Previous(earliest), i = 0; i < 4; i++, per = Period.Previous(per)) olderPeriods.Add(per);
        foreach (var per in olderPeriods) // từ gần đến xa: chỉ số nước lùi dần
        {
            if (await db.Set<BillingPeriod>().AnyAsync(b => b.Period == per && b.ProjectId == srr.Id, ct)) continue;
            var due = Period.Start(per).AddMonths(1).AddDays(14);
            var issuedAt = VnTime.ToUtc(Period.Start(per).AddMonths(1).AddDays(2), new TimeOnly(9, 0));
            foreach (var p in projects)
            {
                var sch = schedules.GetValueOrDefault(p.Id);
                if (sch is null) continue;
                db.Add(new BillingPeriod { ProjectId = p.Id, Period = per, Status = PeriodStatus.Closed, GeneratedAt = issuedAt.AddDays(-1), IssuedAt = issuedAt, IssuedBy = ketoan?.Id });
                var mgmt = sch.Rates.GetValueOrDefault(FeeCodes.Management);
                var tiers = sch.WaterTiers;
                foreach (var a in Occ(p))
                {
                    if (a.HandoverDate is { } h && h > Period.End(per)) continue;
                    var used = 8 + rnd.Next(25);
                    var cur = firstIdx.GetValueOrDefault(a.Id, 100 + rnd.Next(400));
                    var prev = Math.Max(0, cur - used);
                    firstIdx[a.Id] = prev;
                    db.Add(new MeterReading { ProjectId = p.Id, ApartmentId = a.Id, Period = per, Kind = MeterKind.Water, PreviousIndex = prev, CurrentIndex = cur });
                    var inv = new Invoice { ProjectId = p.Id, ApartmentId = a.Id, Period = per, Code = $"{p.Code}-{per}-{a.Code}", PaymentRef = Ref(p.Code, per), DueDate = due, IsPublished = true };
                    var order = 0;
                    void Line(string code, string desc, decimal qty, decimal price) =>
                        inv.Lines.Add(new InvoiceLine { InvoiceId = inv.Id, FeeCode = code, Description = desc, Quantity = qty, UnitPrice = price, Amount = Math.Round(qty * price, 0, MidpointRounding.AwayFromZero), SortOrder = order++ });
                    Line(FeeCodes.Management, $"Phí quản lý {Period.Text(per)} ({a.Area:0.##} m²)", a.Area, mgmt);
                    var parts = WaterCalculator.Split(cur - prev, tiers);
                    for (var i = 0; i < parts.Count; i++) Line(FeeCodes.Water, i == 0 ? $"Nước bậc 1 ({prev:0} → {cur:0})" : $"Nước bậc {i + 1}", parts[i].Quantity, parts[i].UnitPrice);
                    foreach (var v in vehicles.Where(v => v.ApartmentId == a.Id && v.StartDate <= Period.End(per)))
                    {
                        var code = v.Type == VehicleType.Car ? FeeCodes.ParkingCar : FeeCodes.ParkingMotorbike;
                        Line(code, $"Gửi {(v.Type == VehicleType.Car ? "ô tô" : "xe máy")} {v.Plate}", 1, sch.Rates.GetValueOrDefault(code));
                    }
                    inv.Total = inv.Lines.Sum(l => l.Amount);
                    var roll = rnd.Next(100);
                    if (roll < 93)
                    {
                        inv.Paid = inv.Total; inv.Status = InvoiceStatus.Paid;
                        db.Add(new Payment { ProjectId = p.Id, InvoiceId = inv.Id, Amount = inv.Total, Method = rnd.Next(5) == 0 ? PaymentMethod.Cash : PaymentMethod.BankTransfer, Status = PaymentStatus.Confirmed,
                            PaidDate = due.AddDays(-rnd.Next(12)), ConfirmedBy = ketoan?.Id, ConfirmedAt = Vn(due.AddDays(-rnd.Next(0, 5)), 15), Reference = $"FT{rnd.Next(10000000, 99999999)}" });
                    }
                    else if (roll < 96)
                    {
                        var part = Math.Round(inv.Total / 2000) * 1000;
                        inv.Paid = part; inv.Status = InvoiceStatus.Partial;
                        db.Add(new Payment { ProjectId = p.Id, InvoiceId = inv.Id, Amount = part, Method = PaymentMethod.Cash, Status = PaymentStatus.Confirmed, PaidDate = due.AddDays(3),
                            ConfirmedBy = ketoan?.Id, ConfirmedAt = Vn(due.AddDays(3), 10), Note = "Cư dân đóng trước một nửa, hẹn đóng phần còn lại" });
                    }
                    // còn lại: chưa đóng → công nợ lâu ngày cho báo cáo tuổi nợ
                    db.Add(inv);
                }
            }
        }
        await db.SaveChangesAsync(ct);

        // Kỳ gần nhất: một khoản đóng một phần và một khoản chuyển khoản bị từ chối
        var lastPer = await db.Set<BillingPeriod>().Where(b => b.ProjectId == srr.Id).MaxAsync(b => b.Period, ct);
        var unpaid = await db.Set<Invoice>().Where(i => i.ProjectId == srr.Id && i.Period == lastPer && i.Status == InvoiceStatus.Unpaid
            && !db.Set<Payment>().Any(p => p.InvoiceId == i.Id)).OrderBy(i => i.Code).Take(2).ToListAsync(ct);
        if (unpaid.Count == 2)
        {
            var part = Math.Round(unpaid[0].Total * 0.6m / 1000) * 1000;
            unpaid[0].Paid = part; unpaid[0].Status = InvoiceStatus.Partial;
            db.Add(new Payment { ProjectId = srr.Id, InvoiceId = unpaid[0].Id, Amount = part, Method = PaymentMethod.BankTransfer, Status = PaymentStatus.Confirmed, PaidDate = today.AddDays(-4),
                ConfirmedBy = ketoan?.Id, ConfirmedAt = nowUtc.AddDays(-3), Reference = $"FT{rnd.Next(10000000, 99999999)}", Note = "Chuyển thiếu, đã nhắc cư dân" });
            db.Add(new Payment { ProjectId = srr.Id, InvoiceId = unpaid[1].Id, Amount = unpaid[1].Total, Method = PaymentMethod.BankTransfer, Status = PaymentStatus.Rejected, PaidDate = today.AddDays(-6),
                ReportedBy = Householder(unpaid[1].ApartmentId)?.UserId, ConfirmedBy = ketoan?.Id, ConfirmedAt = nowUtc.AddDays(-5),
                RejectReason = "Không thấy giao dịch trên sao kê ngày báo. Vui lòng gửi ảnh biên lai chuyển khoản." });
        }
        await db.SaveChangesAsync(ct);

        // ---------- 3. Phản ánh có trao đổi, nhiều trạng thái, cả 2 dự án ----------
        var tcats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.TicketCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        var seqByPrefix = new Dictionary<string, int>();
        async Task<string> TicketCode(Project p, DateTime createdUtc)
        {
            var prefix = $"PA-{p.Code}-{createdUtc.AddHours(7):yyMM}-";
            if (!seqByPrefix.TryGetValue(prefix, out var n)) n = await db.Set<Ticket>().CountAsync(t => t.Code.StartsWith(prefix), ct);
            seqByPrefix[prefix] = ++n;
            return $"{prefix}{n:0000}";
        }
        var ticketSamples = new (string Cat, string Title, string Desc, TicketPriority Pr)[]
        {
            ("NUOC", "Nước sinh hoạt có màu vàng", "Nước vòi trong căn hộ có màu vàng nhạt từ sáng nay, nhờ BQL kiểm tra bể chứa.", TicketPriority.High),
            ("DIEN", "Ổ cắm phòng khách bị chập", "Ổ cắm gần tivi phát tia lửa khi cắm điện, đã ngắt aptomat.", TicketPriority.Urgent),
            ("TM", "Thang máy dừng không đúng tầng", "Thang máy toà thỉnh thoảng dừng lệch sàn khoảng 5cm ở tầng 3.", TicketPriority.High),
            ("VS", "Hành lang tầng có mùi hôi", "Khu vực gần phòng rác tầng có mùi hôi kéo dài 2 ngày.", TicketPriority.Normal),
            ("XD", "Tường phòng ngủ bị nứt chân chim", "Xuất hiện nhiều vết nứt nhỏ trên tường phòng ngủ phía ngoài.", TicketPriority.Low),
            ("AN", "Xe lạ đỗ chắn lối thoát hiểm", "Có ô tô lạ đỗ chắn lối thoát hiểm tầng hầm từ tối qua.", TicketPriority.High),
            ("GX", "Thẻ xe không quẹt được", "Thẻ xe máy của căn hộ không quẹt được ở cổng hầm B1.", TicketPriority.Normal),
            ("KHAC", "Đề nghị lắp thêm camera sân chơi", "Đề nghị BQL lắp thêm camera khu sân chơi trẻ em.", TicketPriority.Low),
            ("NUOC", "Ống thoát sàn ban công bị nghẹt", "Mưa xong nước đọng ở ban công không thoát được.", TicketPriority.Normal),
            ("DIEN", "Đèn cầu thang bộ không sáng", "Đèn cầu thang bộ từ tầng 4 xuống tầng 2 không sáng.", TicketPriority.Normal),
            ("VS", "Côn trùng xuất hiện nhiều ở sảnh", "Buổi tối có nhiều gián ở khu vực sảnh và thang máy.", TicketPriority.Normal),
            ("XD", "Cửa thoát hiểm tầng bị kẹt", "Cửa thoát hiểm tầng khó mở, bản lề kêu to.", TicketPriority.High),
        };
        var replies = new[] { "BQL đã tiếp nhận, kỹ thuật sẽ liên hệ trong hôm nay.", "Kỹ thuật đã kiểm tra, đang chờ vật tư thay thế.", "Đã xử lý xong, nhờ anh/chị kiểm tra lại giúp BQL." };
        var residentReplies = new[] { "Cảm ơn BQL, khoảng mấy giờ kỹ thuật lên được ạ?", "Đã kiểm tra, ổn rồi ạ.", "Vẫn còn hiện tượng như cũ, nhờ BQL xem lại." };
        foreach (var p in projects)
        {
            var apts = Occ(p);
            var techs = p == srr ? techSrr : techGpk;
            var count = p == srr ? 26 : 14;
            for (var i = 0; i < count; i++)
            {
                var s = ticketSamples[i % ticketSamples.Length];
                var hoursAgo = 6 + rnd.Next(24 * 110);
                var created = nowUtc.AddHours(-hoursAgo);
                var apt = s.Cat is "AN" or "KHAC" && rnd.Next(2) == 0 ? null : Pick(apts);
                var old = hoursAgo > 24 * 7;
                var status = old ? (rnd.Next(10) switch { < 7 => TicketStatus.Closed, < 9 => TicketStatus.Resolved, _ => TicketStatus.Rejected })
                                 : (TicketStatus)rnd.Next(0, 4);
                var assignee = status == TicketStatus.New || techs.Count == 0 ? null : Pick(techs);
                var owner = apt is null ? null : Householder(apt.Id);
                var rating = status == TicketStatus.Closed ? (rnd.Next(10) == 0 ? 2 : 4 + rnd.Next(2)) : (int?)null;
                var t = new Ticket
                {
                    ProjectId = p.Id, Code = await TicketCode(p, created), ApartmentId = apt?.Id, CategoryId = tcats.GetValueOrDefault(s.Cat), Title = s.Title, Description = s.Desc,
                    Priority = s.Pr, Status = status, Channel = apt is null ? TicketChannel.Internal : (TicketChannel)rnd.Next(0, 3), CreatedAt = created,
                    Location = apt is null ? Pick(new[] { "Sảnh chính", "Hầm B1", "Sân chơi", "Hành lang tầng 3" }) : null,
                    ReporterUserId = owner?.UserId, ReporterName = owner?.FullName, ReporterPhone = owner?.Phone, AssigneeId = assignee?.Id,
                    DueAt = created + TicketService.Sla(s.Pr),
                    ResolvedAt = status is TicketStatus.Resolved or TicketStatus.Closed ? created.AddHours(2 + rnd.Next(60)) : null,
                    ClosedAt = status == TicketStatus.Closed ? created.AddHours(70 + rnd.Next(48)) : null,
                    Resolution = status is TicketStatus.Resolved or TicketStatus.Closed ? "Kỹ thuật đã kiểm tra và khắc phục tại chỗ." : status == TicketStatus.Rejected ? "Hạng mục thuộc phạm vi sửa chữa trong căn hộ, cư dân tự thuê đơn vị sửa chữa." : null,
                    Rating = rating, RatingComment = rating is <= 2 ? "Xử lý chậm, phải nhắc nhiều lần." : rating is not null ? "Kỹ thuật nhiệt tình." : null
                };
                db.Add(t);
                // trao đổi: hệ thống ghi nhận, BQL trả lời, cư dân phản hồi, ghi chú nội bộ
                if (assignee is not null)
                    db.Add(new TicketComment { TicketId = t.Id, Content = $"Phân công cho {assignee.FullName}", SystemEvent = "assign", CreatedAt = created.AddMinutes(30), CreatedBy = staff.GetValueOrDefault("cskh")?.Id });
                if (status != TicketStatus.New)
                {
                    db.Add(new TicketComment { TicketId = t.Id, Content = replies[0], CreatedAt = created.AddHours(1), CreatedBy = assignee?.Id });
                    if (owner?.UserId is { } ru && rnd.Next(2) == 0)
                        db.Add(new TicketComment { TicketId = t.Id, Content = residentReplies[0], FromResident = true, CreatedAt = created.AddHours(2), CreatedBy = ru });
                    if (rnd.Next(3) == 0)
                        db.Add(new TicketComment { TicketId = t.Id, Content = "Ghi chú nội bộ: cần báo nhà thầu bảo hành nếu tái diễn.", IsInternal = true, CreatedAt = created.AddHours(3), CreatedBy = assignee?.Id });
                }
                if (status is TicketStatus.Resolved or TicketStatus.Closed)
                    db.Add(new TicketComment { TicketId = t.Id, Content = replies[2], CreatedAt = t.ResolvedAt!.Value, CreatedBy = assignee?.Id });
            }
        }
        await db.SaveChangesAsync(ct);

        // ---------- 4. Tiện ích: thêm tiện ích + lượt đặt quá khứ & sắp tới (không trùng giờ) ----------
        var amenities = await db.Set<Amenity>().Where(a => a.ProjectId == srr.Id || a.ProjectId == gpk.Id).ToListAsync(ct);
        if (!amenities.Any(a => a.ProjectId == gpk.Id && a.Name.Contains("BBQ")))
        {
            var gBbq = new Amenity { ProjectId = gpk.Id, Name = "Khu BBQ tầng thượng", Location = "Tầng thượng toà C", OpenTime = new(10, 0), CloseTime = new(22, 0), SlotMinutes = 120, MaxSlotsPerBooking = 2,
                FeePerSlot = 150_000, Deposit = 300_000, RequiresApproval = true, MaxAdvanceDays = 14, Rules = "Không sử dụng than hoa. Dọn vệ sinh sau khi dùng." };
            db.Add(gBbq); amenities.Add(gBbq);
        }
        var busy = (await db.Set<Booking>().Where(b => b.ProjectId == srr.Id || b.ProjectId == gpk.Id).Select(b => new { b.AmenityId, b.StartAt }).ToListAsync(ct))
            .Select(b => (b.AmenityId, DateOnly.FromDateTime(b.StartAt.AddHours(7)))).ToHashSet();
        var bookingNotes = new[] { "Sinh nhật bé", "Họp mặt gia đình", "Tập luyện cuối tuần", "Họp nhóm cư dân", null, null };
        foreach (var am in amenities)
        {
            var apts = Occ(am.ProjectId == srr.Id ? srr : gpk);
            foreach (var offset in Enumerable.Range(-60, 75).Where(o => o != 0 && rnd.Next(4) == 0))
            {
                var day = today.AddDays(offset);
                if (offset > 0 && offset > am.MaxAdvanceDays) continue;
                if (!busy.Add((am.Id, day))) continue; // mỗi tiện ích một lượt / ngày → không trùng giờ
                var slots = 1 + rnd.Next(Math.Max(1, am.MaxSlotsPerBooking));
                var latest = am.CloseTime.Hour - slots * am.SlotMinutes / 60;
                if (latest <= am.OpenTime.Hour) continue;
                var hour = am.OpenTime.Hour + rnd.Next(latest - am.OpenTime.Hour);
                var apt = Pick(apts);
                var status = offset < 0 ? (rnd.Next(10) switch { < 8 => BookingStatus.Approved, 8 => BookingStatus.Cancelled, _ => BookingStatus.Rejected })
                                        : (am.RequiresApproval && rnd.Next(2) == 0 ? BookingStatus.Pending : BookingStatus.Approved);
                db.Add(new Booking
                {
                    ProjectId = am.ProjectId, AmenityId = am.Id, ApartmentId = apt.Id, BookedByUserId = Householder(apt.Id)?.UserId,
                    StartAt = Vn(day, hour), EndAt = Vn(day, hour).AddMinutes(am.SlotMinutes * slots), Guests = 1 + rnd.Next(15),
                    Fee = am.FeePerSlot * slots, Status = status, Note = Pick(bookingNotes),
                    RejectReason = status == BookingStatus.Rejected ? "Khung giờ đã có sự kiện của BQL." : status == BookingStatus.Cancelled ? "Cư dân huỷ do thay đổi kế hoạch." : null,
                    CreatedAt = Vn(day.AddDays(-2 - rnd.Next(5)), 20)
                });
            }
        }
        await db.SaveChangesAsync(ct);

        // ---------- 5. An ninh: khách ra vào & bưu phẩm 30 ngày ----------
        var purposes = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.VisitPurpose).Select(c => c.Id).ToListAsync(ct);
        var usedCodes = (await db.Set<Visit>().Select(v => v.ProjectId + ":" + v.AccessCode).ToListAsync(ct)).ToHashSet();
        string Code6(Guid pid)
        {
            string c;
            do c = new string(Enumerable.Range(0, 6).Select(_ => codeChars[rnd.Next(codeChars.Length)]).ToArray()); while (!usedCodes.Add(pid + ":" + c));
            return c;
        }
        string[] hoTen = ["Nguyễn Văn Tùng", "Lê Thị Hằng", "Trần Quốc Bảo", "Phạm Minh Thư", "Võ Hoàng Long", "Đặng Thu Trang", "Bùi Đức Anh", "Công ty Điện máy Xanh", "Thợ sửa máy lạnh Hưng", "Grab giao hàng"];
        string[] carriers = ["Giao Hàng Nhanh", "Giao Hàng Tiết Kiệm", "Viettel Post", "Shopee Express", "Lazada Express", "J&T Express", "Ninja Van"];
        foreach (var p in projects)
        {
            var apts = Occ(p);
            var visitsPerDay = p == srr ? 3 : 1;
            for (var d = -30; d <= 1; d++)
            {
                var day = today.AddDays(d);
                for (var k = 0; k < visitsPerDay + rnd.Next(2); k++)
                {
                    var apt = Pick(apts);
                    var walkIn = rnd.Next(3) == 0;
                    var status = d < 0 ? (rnd.Next(12) switch { 0 => VisitStatus.Cancelled, 1 => VisitStatus.Expired, _ => VisitStatus.CheckedOut })
                                       : d == 0 ? (rnd.Next(3) switch { 0 => VisitStatus.Registered, 1 => VisitStatus.CheckedIn, _ => VisitStatus.CheckedOut }) : VisitStatus.Registered;
                    var inAt = status is VisitStatus.CheckedIn or VisitStatus.CheckedOut ? Vn(day, 8 + rnd.Next(11), rnd.Next(60)) : (DateTime?)null;
                    if (inAt > nowUtc) { inAt = nowUtc.AddMinutes(-20 - rnd.Next(60)); }
                    db.Add(new Visit
                    {
                        ProjectId = p.Id, ApartmentId = apt.Id, VisitorName = Pick(hoTen), Phone = $"09{rnd.Next(10000000, 99999999)}", GroupSize = 1 + rnd.Next(3),
                        PurposeId = purposes.Count > 0 ? Pick(purposes) : null, VisitDate = day, AccessCode = Code6(p.Id), IsWalkIn = walkIn,
                        RegisteredByUserId = walkIn ? null : Householder(apt.Id)?.UserId, Status = status, CheckInAt = inAt,
                        CheckOutAt = status == VisitStatus.CheckedOut && inAt is { } ci ? (ci.AddHours(1 + rnd.Next(3)) is var co && co < nowUtc ? co : nowUtc.AddMinutes(-5)) : null,
                        GuardId = inAt is null || guards.Count == 0 || p != srr ? null : Pick(guards).Id,
                        VehiclePlate = rnd.Next(3) == 0 ? $"59-{(char)('A' + rnd.Next(8))}{rnd.Next(1, 9)} {rnd.Next(100, 999)}.{rnd.Next(10, 99)}" : null,
                        CreatedAt = Vn(day.AddDays(-1), 19)
                    });
                }
                for (var k = 0; k < (p == srr ? 2 : 1) && d <= 0; k++)
                {
                    var apt = Pick(apts);
                    var received = Vn(day, 9 + rnd.Next(9), rnd.Next(60));
                    if (received > nowUtc) received = nowUtc.AddHours(-1);
                    var st = d < -2 ? (rnd.Next(15) == 0 ? ParcelStatus.Returned : ParcelStatus.PickedUp) : (rnd.Next(2) == 0 ? ParcelStatus.Received : ParcelStatus.PickedUp);
                    db.Add(new Parcel
                    {
                        ProjectId = p.Id, ApartmentId = apt.Id, Carrier = Pick(carriers), TrackingNo = $"VN{rnd.Next(100000000, 999999999)}", Description = Pick(new[] { "Hộp nhỏ", "Thùng carton", "Phong bì", "Túi nilon", "2 kiện" }),
                        RecipientName = Householder(apt.Id)?.FullName, ReceivedAt = received, Status = st, Shelf = $"K{1 + rnd.Next(4)}",
                        PickedUpAt = st == ParcelStatus.Received ? null : received.AddHours(3 + rnd.Next(30)) is var pu && pu < nowUtc ? pu : nowUtc,
                        PickedUpBy = st == ParcelStatus.PickedUp ? Householder(apt.Id)?.FullName : st == ParcelStatus.Returned ? "Hoàn bưu tá (quá 7 ngày)" : null
                    });
                }
            }
        }
        await db.SaveChangesAsync(ct);

        // ---------- 6. Thông báo có lượt đọc / xác nhận ----------
        var ncats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.NoticeCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        var residentUsers = members.Where(m => m.Resident!.UserId != null).Select(m => (m.Resident!.UserId!.Value, m.Apartment?.ProjectId ?? apartments.First(a => a.Id == m.ApartmentId).ProjectId)).Distinct().ToList();
        Notice N(Project p, string cat, string title, string content, int daysAgo, NoticeStatus st = NoticeStatus.Published, bool ack = false, bool pin = false, List<Guid>? bld = null) => new()
        {
            ProjectId = p.Id, CategoryId = ncats.GetValueOrDefault(cat), Title = title, Content = content, Status = st, RequireAck = ack, IsPinned = pin, BuildingIds = bld ?? [],
            PublishedAt = st == NoticeStatus.Draft ? null : nowUtc.AddDays(-daysAgo), CreatedAt = nowUtc.AddDays(-daysAgo - 1), PushSent = st != NoticeStatus.Draft,
            ExpireOn = st == NoticeStatus.Archived ? today.AddDays(-daysAgo + 7) : null
        };
        var notices = new List<Notice>
        {
            N(srr, "BT", "Bảo trì thang máy toà B", "Thang máy toà B tạm dừng từ 9h–11h sáng thứ Bảy để bảo trì định kỳ. Mong quý cư dân thông cảm.", 3, ack: true, bld: [bB.Id]),
            N(srr, "SK", "Ngày hội gia đình Sunrise", "Mời quý cư dân tham gia Ngày hội gia đình với nhiều trò chơi cho trẻ em tại sân trung tâm vào Chủ nhật này.", 6, pin: true),
            N(srr, "CHUNG", "Quy định giờ thi công sửa chữa căn hộ", "Thời gian thi công: 8h–11h30 và 13h30–17h các ngày từ thứ Hai đến thứ Bảy. Không thi công Chủ nhật và ngày lễ.", 40, NoticeStatus.Archived),
            N(srr, "ANTT", "Kiểm tra hệ thống báo cháy", "Đơn vị PCCC kiểm tra chuông báo cháy, quý cư dân có thể nghe tiếng chuông thử trong 5–10 giây.", 25, NoticeStatus.Archived, ack: true),
            N(srr, "PHI", "Nhắc thanh toán phí dịch vụ", "Một số căn hộ chưa thanh toán phí kỳ trước. Vui lòng thanh toán trước ngày 25 để tránh gián đoạn dịch vụ.", 2),
            N(gpk, "CHUNG", "Chào mừng cư dân Green Park dùng app", "BQL đã triển khai app Cư dân: xem hoá đơn, thanh toán VietQR, gửi phản ánh, đặt tiện ích và đăng ký khách.", 50, pin: true),
            N(gpk, "CATDN", "Tạm ngưng cấp điện khu thương mại", "Điện lực cắt điện khu thương mại tầng 1 từ 7h–9h để bảo trì trạm biến áp. Căn hộ không bị ảnh hưởng.", 12, ack: true),
            N(gpk, "PHI", "Thông báo phí dịch vụ tháng này", "Hoá đơn đã gửi trên app. Quý cư dân quét mã VietQR để thanh toán nhanh.", 9),
            N(gpk, "SK", "Lớp yoga miễn phí cho cư dân", "Lớp yoga sáng thứ Bảy tại phòng gym, đăng ký tại quầy lễ tân.", 0, NoticeStatus.Draft),
        };
        db.AddRange(notices);
        foreach (var n in notices.Where(n => n.Status != NoticeStatus.Draft))
            foreach (var (uid, pid) in residentUsers.Where(x => x.Item2 == n.ProjectId))
                if (rnd.Next(10) < 7)
                {
                    var read = n.PublishedAt!.Value.AddHours(1 + rnd.Next(48));
                    db.Add(new NoticeRead { NoticeId = n.Id, UserId = uid, ReadAt = read < nowUtc ? read : nowUtc, AcknowledgedAt = n.RequireAck && rnd.Next(4) > 0 ? (read < nowUtc ? read : nowUtc) : null });
                }
        await db.SaveChangesAsync(ct);

        // ---------- 7. Thiết bị & bảo trì: Green Park + bổ sung Sunrise, nhật ký 12 tháng ----------
        var acats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.AssetCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        var vendor = await db.Set<Partner>().FirstOrDefaultAsync(ct);
        var pccc = new Partner { Code = "PCCCSG", Name = "Công ty PCCC Sài Gòn (mẫu)", Phone = "028 3777 1122", Kind = vendor?.Kind ?? default };
        if (!await db.Set<Partner>().AnyAsync(x => x.Code == pccc.Code, ct)) db.Add(pccc);
        var bC = buildings.FirstOrDefault(b => b.ProjectId == gpk.Id);
        Asset A(Project p, string code, string name, string cat, Building? b, string loc, AssetStatus st = AssetStatus.Operating, int ageYears = 2) => new()
        {
            ProjectId = p.Id, BuildingId = b?.Id, Code = code, Name = name, CategoryId = acats.GetValueOrDefault(cat), Location = loc, Status = st,
            InstalledOn = today.AddYears(-ageYears), WarrantyUntil = today.AddYears(-ageYears + 3), VendorId = cat == "TM" ? vendor?.Id : cat == "PCCC" ? pccc.Id : null,
            Manufacturer = cat == "TM" ? "Mitsubishi" : cat == "MP" ? "Cummins" : null
        };
        var existingCodes = (await db.Set<Asset>().Select(a => a.ProjectId + ":" + a.Code).ToListAsync(ct)).ToHashSet();
        var newAssets = new List<Asset>
        {
            A(srr, "CAM-01", "Hệ thống camera giám sát 64 kênh", "CAM", null, "Phòng bảo vệ"),
            A(srr, "TBA-01", "Trạm biến áp 1250kVA", "TBA", null, "Khu kỹ thuật ngoài trời", ageYears: 3),
            A(srr, "HB-01", "Hệ thống lọc hồ bơi", "HB", null, "Tầng 5 khối đế", AssetStatus.Broken),
            A(gpk, "TM-C1", "Thang máy số 1 toà C", "TM", bC, "Sảnh toà C"),
            A(gpk, "TM-C2", "Thang máy số 2 toà C", "TM", bC, "Sảnh toà C"),
            A(gpk, "MP-01", "Máy phát điện dự phòng 300kVA", "MP", null, "Phòng kỹ thuật tầng hầm"),
            A(gpk, "BOM-01", "Bơm nước sinh hoạt", "BOM", bC, "Phòng bơm tầng hầm"),
            A(gpk, "PCCC-01", "Tủ trung tâm báo cháy", "PCCC", bC, "Phòng bảo vệ"),
            A(gpk, "CAM-01", "Camera kiểm soát ra vào", "CAM", null, "Cổng chính", ageYears: 1),
        }.Where(a => !existingCodes.Contains(a.ProjectId + ":" + a.Code)).ToList();
        db.AddRange(newAssets);
        foreach (var a in newAssets)
        {
            var interval = a.Code.StartsWith("TM") ? 30 : a.Code.StartsWith("MP") ? 7 : a.Code.StartsWith("PCCC") ? 90 : 60;
            db.Add(new MaintenancePlan { AssetId = a.Id, Title = a.Code.StartsWith("TM") ? "Bảo trì thang máy định kỳ" : $"Kiểm tra định kỳ {a.Name.ToLowerInvariant()}", IntervalDays = interval,
                NextDueOn = today.AddDays(rnd.Next(-5, interval)), Checklist = "Kiểm tra tổng quát\nVệ sinh thiết bị\nGhi nhận thông số vận hành" });
        }
        // nhật ký bảo trì 12 tháng cho mọi thiết bị (chi phí để làm báo cáo)
        var allAssets = await db.Set<Asset>().Where(a => a.ProjectId == srr.Id || a.ProjectId == gpk.Id).ToListAsync(ct);
        allAssets.AddRange(newAssets.Where(n => allAssets.All(x => x.Id != n.Id)));
        foreach (var a in allAssets)
        {
            var monthly = a.Code.StartsWith("TM");
            for (var m = 1; m <= 12; m++)
            {
                if (!monthly && m % 3 != 0) continue;
                var date = today.AddMonths(-m).AddDays(rnd.Next(-5, 5));
                var repair = rnd.Next(8) == 0;
                db.Add(new MaintenanceLog
                {
                    AssetId = a.Id, PerformedOn = date, Kind = repair ? "Sửa chữa" : "Định kỳ",
                    Content = repair ? "Thay linh kiện hỏng sau sự cố." : monthly ? "Bảo trì tháng: kiểm tra cáp, bôi trơn ray, thử phanh." : "Kiểm tra định kỳ theo quý.",
                    PerformedBy = a.VendorId is not null ? (a.VendorId == pccc.Id ? pccc.Name : vendor?.Name) : (a.ProjectId == srr.Id ? techSrr.FirstOrDefault()?.FullName : techGpk.FirstOrDefault()?.FullName),
                    Cost = repair ? 1_500_000 + rnd.Next(10) * 500_000 : monthly ? 2_500_000 : 800_000 + rnd.Next(5) * 100_000,
                    Result = repair ? "Đã khắc phục" : "Đạt"
                });
            }
        }
        await db.SaveChangesAsync(ct);

        await MarkAsync(db, DemoTopUpMarker, ct);
        log.LogInformation("Đã bổ sung dữ liệu mẫu: 6 kỳ phí, phản ánh, tiện ích, khách, bưu phẩm, thông báo, thiết bị.");
    }
}
