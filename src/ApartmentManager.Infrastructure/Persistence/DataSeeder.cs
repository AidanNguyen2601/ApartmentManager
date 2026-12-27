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
using Microsoft.Extensions.Options;
using P = ApartmentManager.SharedKernel.Permissions;

namespace ApartmentManager.Infrastructure.Persistence;

public sealed class SeedOptions
{
    public string AdminPassword { get; set; } = "Admin@2026";
    /// <summary>Tạo dữ liệu mẫu (2 dự án, căn hộ, cư dân, hoá đơn...). Tắt khi triển khai thật.</summary>
    public bool Demo { get; set; } = true;
    public string DemoPassword { get; set; } = "Demo@2026";
}

/// <summary>Áp migration và tạo dữ liệu khởi tạo. Chạy lại nhiều lần an toàn (chỉ tạo khi chưa có).</summary>
public sealed partial class DataSeeder(DbContextOptions<AppDbContext> options, IPasswordHasher hasher, IOptions<SeedOptions> seed, ILogger<DataSeeder> log,
    ApartmentManager.Modules.Reports.ReportDatabase reportDb)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync(ct);
        await EnsureReportAccountAsync(db, ct);
        if (await db.Set<AppRole>().AnyAsync(ct))
        {
            await UpgradePermissionsAsync(db, ct);
            if (seed.Value.Demo) await TopUpDemoAsync(db, ct);
            return;
        }

        log.LogInformation("Khởi tạo dữ liệu ban đầu...");
        var roles = SeedRoles(db);
        var admin = new AppUser { UserName = "admin", FullName = "Quản trị hệ thống", Kind = UserKind.Staff, PasswordHash = hasher.Hash(seed.Value.AdminPassword), MustChangePassword = true };
        admin.Roles.Add(new UserRole { UserId = admin.Id, RoleId = roles["ADMIN"].Id });
        db.Add(admin);
        SeedCatalogs(db);
        await db.SaveChangesAsync(ct);

        await MarkAllSplitsAsync(db, ct); // vai trò mới tạo đã theo bộ quyền hiện tại
        if (seed.Value.Demo)
        {
            await SeedDemoAsync(db, roles, admin, ct);
            await TopUpDemoAsync(db, ct);
        }
        log.LogInformation("Đã khởi tạo dữ liệu. Đăng nhập: admin / (Seed:AdminPassword)");
    }

    private static Dictionary<string, AppRole> SeedRoles(AppDbContext db)
    {
        AppRole R(string code, string name, string desc, params string[] perms) => new() { Code = code, Name = name, Description = desc, IsSystem = true, Permissions = [.. perms] };
        var list = new[]
        {
            R("ADMIN", "Quản trị hệ thống", "Toàn quyền, mọi dự án", P.All.Select(x => x.Code).ToArray()),
            R("TRUONGBQL", "Trưởng ban quản lý", "Điều hành toàn bộ nghiệp vụ dự án được giao",
                P.ProjectManage, P.CatalogManage, P.ResidentView, P.ResidentManage, P.ResidentDelete, P.VehicleManage, P.BillingView, P.BillingManage, P.BillingIssue, P.BillingCollect, P.MeterRecord, P.ReportExport,
                P.TicketView, P.TicketManage, P.TicketHandle, P.AmenityManage, P.AmenityApprove, P.NoticeManage, P.NoticePublish, P.SecurityDesk, P.OpsManage),
            R("KETOAN", "Kế toán", "Bảng giá, lập hoá đơn nháp, thu phí, công nợ (phát hành do Trưởng BQL duyệt)", P.BillingView, P.BillingManage, P.BillingCollect, P.MeterRecord, P.ResidentView, P.ReportExport),
            R("CSKH", "Chăm sóc khách hàng / Lễ tân", "Hồ sơ cư dân, phản ánh, tiện ích, soạn thông báo (Trưởng BQL đăng)",
                P.ResidentView, P.ResidentManage, P.VehicleManage, P.TicketView, P.TicketManage, P.AmenityManage, P.AmenityApprove, P.NoticeManage, P.SecurityDesk, P.BillingView),
            R("KYTHUAT", "Kỹ thuật", "Xử lý phản ánh, bảo trì thiết bị, ghi chỉ số", P.TicketView, P.TicketHandle, P.OpsManage, P.MeterRecord),
            R("BAOVE", "Bảo vệ", "Kiểm soát khách ra vào, nhận bưu phẩm", P.SecurityDesk),
        };
        db.AddRange(list);
        return list.ToDictionary(r => r.Code);
    }

    private static void SeedCatalogs(AppDbContext db)
    {
        void Add(CatalogCategory c, params (string Code, string Name)[] items)
        {
            var i = 0;
            foreach (var (code, name) in items) db.Add(new CatalogItem { Category = c, Code = code, Name = name, SortOrder = ++i });
        }
        Add(CatalogCategory.TicketCategory, ("DIEN", "Điện"), ("NUOC", "Cấp thoát nước"), ("TM", "Thang máy"), ("VS", "Vệ sinh môi trường"),
            ("AN", "An ninh - Trật tự"), ("XD", "Kết cấu - Thấm dột"), ("GX", "Bãi xe"), ("KHAC", "Khác"));
        Add(CatalogCategory.NoticeCategory, ("CHUNG", "Thông báo chung"), ("CATDN", "Tạm ngưng điện / nước"), ("BT", "Bảo trì - Bảo dưỡng"),
            ("PHI", "Phí dịch vụ"), ("SK", "Sự kiện cộng đồng"), ("ANTT", "An ninh - PCCC"));
        Add(CatalogCategory.AssetCategory, ("TM", "Thang máy"), ("PCCC", "Phòng cháy chữa cháy"), ("BOM", "Bơm nước"), ("MP", "Máy phát điện"),
            ("CAM", "Camera - Kiểm soát ra vào"), ("TBA", "Trạm biến áp"), ("HB", "Hồ bơi"));
        Add(CatalogCategory.VisitPurpose, ("THAM", "Thăm người thân"), ("GV", "Giúp việc"), ("SC", "Sửa chữa / thi công"), ("GH", "Giao hàng"), ("KHAC", "Khác"));
        Add(CatalogCategory.Relation, ("CHU", "Chủ hộ"), ("VC", "Vợ / chồng"), ("CON", "Con"), ("BM", "Bố / mẹ"), ("THUE", "Người thuê"), ("KHAC", "Khác"));
    }

    private async Task SeedDemoAsync(AppDbContext db, Dictionary<string, AppRole> roles, AppUser admin, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var nowUtc = DateTime.UtcNow;
        var rnd = new Random(2026);
        var curPeriod = Period.Of(today);
        var lastPeriod = Period.Previous(curPeriod);
        var prevPeriod = Period.Previous(lastPeriod);

        // ---- Dự án, toà, căn hộ ----
        // Tài khoản ngân hàng mẫu (không có thật) — đổi sang tài khoản thu phí thật trước khi dùng.
        var srr = new Project
        {
            Code = "SRR", Name = "Sunrise Riverside", Address = "25 Nguyễn Hữu Thọ, Phước Kiển, Nhà Bè, TP.HCM", Investor = "Công ty CP Địa ốc Bình Minh (mẫu)",
            Hotline = "028 3600 1234", Email = "bql.srr@example.vn", BankBin = "970436", BankName = "Vietcombank", BankAccountNo = "0000123456789", BankAccountName = "BQL CHUNG CU SUNRISE RIVERSIDE"
        };
        var gpk = new Project
        {
            Code = "GPK", Name = "Green Park", Address = "120 Phạm Văn Đồng, Hiệp Bình Chánh, Thủ Đức, TP.HCM", Investor = "Công ty TNHH Xanh (mẫu)",
            Hotline = "028 3700 5678", Email = "bql.gpk@example.vn", BankBin = "970422", BankName = "MB Bank", BankAccountNo = "0000987654321", BankAccountName = "BQL CHUNG CU GREEN PARK"
        };
        db.AddRange(srr, gpk);
        var bA = new Building { ProjectId = srr.Id, Code = "A", Name = "Toà A", Floors = 6, SortOrder = 1 };
        var bB = new Building { ProjectId = srr.Id, Code = "B", Name = "Toà B", Floors = 5, SortOrder = 2 };
        var bC = new Building { ProjectId = gpk.Id, Code = "C", Name = "Toà C", Floors = 4, SortOrder = 1 };
        db.AddRange(bA, bB, bC);
        var apartments = new List<Apartment>();
        void Gen(Project p, Building b, int toFloor, int units)
        {
            for (var f = 2; f <= toFloor; f++)
                for (var u = 1; u <= units; u++)
                {
                    var area = u switch { 1 => 68.5m, 2 => 75.2m, 3 => 92.4m, _ => 105.8m };
                    apartments.Add(new Apartment
                    {
                        ProjectId = p.Id, BuildingId = b.Id, Code = $"{b.Code}-{f:00}.{u:00}", Floor = f, Area = area,
                        Type = f == toFloor && u == units ? ApartmentType.Penthouse : ApartmentType.Apartment, HandoverDate = today.AddMonths(-14 - rnd.Next(6))
                    });
                }
        }
        Gen(srr, bA, 6, 4);
        Gen(srr, bB, 5, 4);
        Gen(gpk, bC, 4, 3);
        db.AddRange(apartments);

        // ---- Phòng ban, nhân viên ----
        var dBql = new Department { Code = "BQL", Name = "Ban quản lý", SortOrder = 1, Phone = srr.Hotline };
        var dKt = new Department { Code = "KTOAN", Name = "Kế toán", SortOrder = 2 };
        var dKy = new Department { Code = "KYTHUAT", Name = "Kỹ thuật", SortOrder = 3 };
        var dAn = new Department { Code = "ANNINH", Name = "An ninh", SortOrder = 4 };
        db.AddRange(dBql, dKt, dKy, dAn);
        var pTr = new Position { Code = "TBQL", Name = "Trưởng ban quản lý", Level = 1 };
        var pNv = new Position { Code = "NV", Name = "Nhân viên", Level = 5 };
        db.AddRange(pTr, pNv);

        var pwd = hasher.Hash(seed.Value.DemoPassword);
        AppUser Staff(string user, string name, Department d, Position p, string phone, string role, params Project[] projects)
        {
            var u = new AppUser { UserName = user, FullName = name, Kind = UserKind.Staff, DepartmentId = d.Id, PositionId = p.Id, Phone = phone, Email = $"{user}@example.vn", PasswordHash = pwd, LastProjectId = projects[0].Id };
            u.Roles.Add(new UserRole { UserId = u.Id, RoleId = roles[role].Id });
            foreach (var pr in projects) u.Projects.Add(new UserProject { UserId = u.Id, ProjectId = pr.Id });
            db.Add(u);
            return u;
        }
        var truongbql = Staff("truongbql", "Trần Minh Quân", dBql, pTr, "0909100001", "TRUONGBQL", srr, gpk);
        var ketoan = Staff("ketoan", "Lê Thị Thu Hà", dKt, pNv, "0909100002", "KETOAN", srr, gpk);
        var cskh = Staff("cskh", "Phạm Ngọc Lan", dBql, pNv, "0909100003", "CSKH", srr);
        var kythuat = Staff("kythuat", "Võ Thành Tâm", dKy, pNv, "0909100004", "KYTHUAT", srr);
        var kythuat2 = Staff("kythuat2", "Đặng Văn Hùng", dKy, pNv, "0909100005", "KYTHUAT", srr);
        var baove = Staff("baove", "Nguyễn Văn Bảo", dAn, pNv, "0909100006", "BAOVE", srr);
        admin.LastProjectId = srr.Id;

        // ---- Cư dân ----
        string[] ho = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý"];
        string[] demNam = ["Văn", "Minh", "Quốc", "Đức", "Hoàng", "Thanh"];
        string[] demNu = ["Thị", "Ngọc", "Thu", "Thanh", "Mai", "Kim"];
        string[] tenNam = ["Anh", "Bình", "Cường", "Dũng", "Hải", "Khoa", "Long", "Nam", "Phúc", "Sơn", "Tuấn", "Vinh"];
        string[] tenNu = ["An", "Chi", "Diệp", "Hạnh", "Hương", "Lan", "Linh", "My", "Nhung", "Thảo", "Trang", "Vy"];
        string Name(bool male) => $"{ho[rnd.Next(ho.Length)]} {(male ? demNam : demNu)[rnd.Next(6)]} {(male ? tenNam : tenNu)[rnd.Next(12)]}";

        var occupied = apartments.Where((a, i) => i % 7 != 3).ToList(); // ~85% có người ở
        var residents = new List<Resident>();
        var members = new List<ApartmentMember>();
        var vehicles = new List<Vehicle>();
        var phoneSeq = 1;
        AppUser? demoResidentUser = null;
        Apartment? demoApt = null;
        foreach (var (a, idx) in occupied.Select((a, i) => (a, i)))
        {
            var rented = idx % 6 == 5;
            var male = rnd.Next(2) == 0;
            var owner = new Resident
            {
                ProjectId = a.ProjectId, FullName = Name(male), Phone = $"0901{phoneSeq++:000000}", Gender = male ? Gender.Male : Gender.Female,
                DateOfBirth = new DateOnly(1965 + rnd.Next(30), 1 + rnd.Next(12), 1 + rnd.Next(28)), IdNumber = $"0790{rnd.Next(10000000, 99999999)}"
            };
            owner.Email = $"cudan{phoneSeq - 1}@example.vn";
            residents.Add(owner);
            members.Add(new ApartmentMember { ApartmentId = a.Id, ResidentId = owner.Id, Role = MemberRole.Owner, IsHouseholder = !rented, MoveInDate = a.HandoverDate, ResidenceRegistered = true, MoveOutDate = rented ? a.HandoverDate!.Value.AddMonths(2) : null });
            if (rented)
            {
                var t = new Resident { ProjectId = a.ProjectId, FullName = Name(!male), Phone = $"0901{phoneSeq++:000000}", Gender = male ? Gender.Female : Gender.Male };
                residents.Add(t);
                members.Add(new ApartmentMember { ApartmentId = a.Id, ResidentId = t.Id, Role = MemberRole.Tenant, IsHouseholder = true, MoveInDate = today.AddMonths(-8), ResidenceRegistered = rnd.Next(3) > 0 });
                a.Status = ApartmentStatus.Rented;
            }
            else
            {
                a.Status = ApartmentStatus.Occupied;
                var spouse = new Resident { ProjectId = a.ProjectId, FullName = Name(!male), Gender = male ? Gender.Female : Gender.Male, Phone = rnd.Next(2) == 0 ? $"0901{phoneSeq++:000000}" : null };
                residents.Add(spouse);
                members.Add(new ApartmentMember { ApartmentId = a.Id, ResidentId = spouse.Id, Role = MemberRole.Family, MoveInDate = a.HandoverDate, ResidenceRegistered = true });
                if (rnd.Next(3) == 0)
                {
                    var child = new Resident { ProjectId = a.ProjectId, FullName = $"{owner.FullName.Split(' ')[0]} {(rnd.Next(2) == 0 ? "Gia" : "Bảo")} {tenNam[rnd.Next(12)]}", DateOfBirth = today.AddYears(-6 - rnd.Next(10)) };
                    residents.Add(child);
                    members.Add(new ApartmentMember { ApartmentId = a.Id, ResidentId = child.Id, Role = MemberRole.Family, MoveInDate = a.HandoverDate, ResidenceRegistered = rnd.Next(4) > 0 });
                }
            }
            // xe
            var motorbikes = 1 + rnd.Next(2);
            for (var m = 0; m < motorbikes; m++)
                vehicles.Add(new Vehicle { ProjectId = a.ProjectId, ApartmentId = a.Id, Type = VehicleType.Motorbike, Plate = $"59-{(char)('A' + rnd.Next(8))}{rnd.Next(1, 9)} {rnd.Next(100, 999)}.{rnd.Next(10, 99)}", Brand = rnd.Next(2) == 0 ? "Honda" : "Yamaha", CardNo = $"{a.Code.Replace("-", "").Replace(".", "")}M{m + 1}", StartDate = today.AddMonths(-10) });
            if (rnd.Next(4) == 0)
                vehicles.Add(new Vehicle { ProjectId = a.ProjectId, ApartmentId = a.Id, Type = VehicleType.Car, Plate = $"51{(char)('F' + rnd.Next(4))}-{rnd.Next(100, 999)}.{rnd.Next(10, 99)}", Brand = rnd.Next(2) == 0 ? "Toyota" : "Mazda", CardNo = $"{a.Code.Replace("-", "").Replace(".", "")}C1", StartDate = today.AddMonths(-6) });

            if (demoResidentUser is null && a.ProjectId == srr.Id && !rented)
            {
                owner.FullName = "Nguyễn Hoàng Minh"; owner.Phone = "0901234567"; owner.Gender = Gender.Male; owner.Email = "cudan.demo@example.vn";
                demoResidentUser = new AppUser { UserName = owner.Phone, FullName = owner.FullName, Phone = owner.Phone, Email = owner.Email, Kind = UserKind.Resident, PasswordHash = pwd };
                db.Add(demoResidentUser);
                owner.UserId = demoResidentUser.Id;
                demoApt = a;
            }
        }
        // mỗi chủ hộ khác có tài khoản app (cùng mật khẩu demo) để thử thông báo
        foreach (var m in members.Where(m => m.IsHouseholder && m.MoveOutDate == null).Take(12))
        {
            var r = residents.First(x => x.Id == m.ResidentId);
            if (r.UserId is not null || r.Phone is null) continue;
            var u = new AppUser { UserName = r.Phone, FullName = r.FullName, Phone = r.Phone, Kind = UserKind.Resident, PasswordHash = pwd };
            db.Add(u); r.UserId = u.Id;
        }
        db.AddRange(residents); db.AddRange(members); db.AddRange(vehicles);

        // ---- Bảng giá ----
        foreach (var p in new[] { srr, gpk })
            db.Add(new FeeSchedule
            {
                ProjectId = p.Id, DueDay = 15, TransferPrefix = p.Code, WaterTiers = FeeSchedule.DefaultWaterTiers(),
                Rates = new()
                {
                    [FeeCodes.Management] = p == srr ? 12_000 : 9_500, [FeeCodes.Electricity] = 0,
                    [FeeCodes.ParkingBicycle] = 30_000, [FeeCodes.ParkingMotorbike] = 120_000, [FeeCodes.ParkingEBike] = 150_000, [FeeCodes.ParkingCar] = p == srr ? 1_500_000 : 1_200_000
                },
                InvoiceNote = "Quý cư dân vui lòng chuyển khoản đúng nội dung để hệ thống đối chiếu tự động. Mọi thắc mắc liên hệ hotline BQL."
            });

        // ---- Chỉ số nước 3 kỳ & hoá đơn 2 kỳ trước (kỳ trước: phát hành, phần lớn đã thu) ----
        var tiers = FeeSchedule.DefaultWaterTiers();
        var readings = new List<MeterReading>();
        var water = new Dictionary<Guid, decimal>();
        foreach (var a in occupied) water[a.Id] = 100 + rnd.Next(400);
        foreach (var per in new[] { prevPeriod, lastPeriod, curPeriod })
            foreach (var a in occupied)
            {
                if (per == curPeriod && rnd.Next(3) == 0) continue; // kỳ hiện tại mới ghi được một phần
                var used = 8 + rnd.Next(25);
                readings.Add(new MeterReading { ProjectId = a.ProjectId, ApartmentId = a.Id, Period = per, Kind = MeterKind.Water, PreviousIndex = water[a.Id], CurrentIndex = water[a.Id] + used });
                water[a.Id] += used;
            }
        db.AddRange(readings);

        var codeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        string Ref(string prefix, int per) => $"{prefix}{per % 10000:0000}{new string(Enumerable.Range(0, 6).Select(_ => codeChars[rnd.Next(codeChars.Length)]).ToArray())}";
        var invoices = new List<Invoice>();
        var payments = new List<Payment>();
        foreach (var per in new[] { prevPeriod, lastPeriod })
        {
            foreach (var p in new[] { srr, gpk })
                db.Add(new BillingPeriod { ProjectId = p.Id, Period = per, Status = per == prevPeriod ? PeriodStatus.Closed : PeriodStatus.Issued, GeneratedAt = nowUtc.AddDays(-35), IssuedAt = nowUtc.AddDays(-33), IssuedBy = ketoan.Id });
            var due = Period.Start(per).AddMonths(1).AddDays(14);
            foreach (var a in occupied)
            {
                var p = a.ProjectId == srr.Id ? srr : gpk;
                var inv = new Invoice { ProjectId = p.Id, ApartmentId = a.Id, Period = per, Code = $"{p.Code}-{per}-{a.Code}", PaymentRef = Ref(p.Code, per), DueDate = due, IsPublished = true };
                var order = 0;
                void Line(string code, string desc, decimal qty, decimal price) =>
                    inv.Lines.Add(new InvoiceLine { InvoiceId = inv.Id, FeeCode = code, Description = desc, Quantity = qty, UnitPrice = price, Amount = Math.Round(qty * price, 0, MidpointRounding.AwayFromZero), SortOrder = order++ });
                Line(FeeCodes.Management, $"Phí quản lý {Period.Text(per)} ({a.Area:0.##} m²)", a.Area, p == srr ? 12_000 : 9_500);
                var r = readings.First(x => x.ApartmentId == a.Id && x.Period == per);
                var parts = WaterCalculator.Split(r.Consumption, tiers);
                for (var i = 0; i < parts.Count; i++) Line(FeeCodes.Water, i == 0 ? $"Nước bậc 1 ({r.PreviousIndex:0} → {r.CurrentIndex:0})" : $"Nước bậc {i + 1}", parts[i].Quantity, parts[i].UnitPrice);
                foreach (var v in vehicles.Where(v => v.ApartmentId == a.Id))
                    Line(v.Type == VehicleType.Car ? FeeCodes.ParkingCar : FeeCodes.ParkingMotorbike, $"Gửi {(v.Type == VehicleType.Car ? "ô tô" : "xe máy")} {v.Plate}", 1,
                        v.Type == VehicleType.Car ? (p == srr ? 1_500_000 : 1_200_000) : 120_000);
                inv.Total = inv.Lines.Sum(l => l.Amount);
                var paidAll = per == prevPeriod ? rnd.Next(10) > 0 : rnd.Next(10) > 3;
                if (paidAll)
                {
                    inv.Paid = inv.Total; inv.Status = InvoiceStatus.Paid;
                    payments.Add(new Payment { ProjectId = p.Id, InvoiceId = inv.Id, Amount = inv.Total, Method = rnd.Next(4) == 0 ? PaymentMethod.Cash : PaymentMethod.BankTransfer, Status = PaymentStatus.Confirmed, PaidDate = due.AddDays(-rnd.Next(10)), ConfirmedBy = ketoan.Id, ConfirmedAt = nowUtc.AddDays(-rnd.Next(5, 30)), Reference = $"FT{rnd.Next(10000000, 99999999)}" });
                }
                invoices.Add(inv);
            }
        }
        // một khoản cư dân báo chuyển khoản đang chờ xác nhận
        var pendingInv = invoices.First(i => i.Period == lastPeriod && i.Status == InvoiceStatus.Unpaid && i.ProjectId == srr.Id);
        var pendingReporter = residents.First(r => r.UserId != null && members.Any(m => m.ResidentId == r.Id && m.ApartmentId == pendingInv.ApartmentId)) is { } rr ? rr.UserId : null;
        payments.Add(new Payment { ProjectId = srr.Id, InvoiceId = pendingInv.Id, Amount = pendingInv.Total, Method = PaymentMethod.BankTransfer, Status = PaymentStatus.PendingConfirm, PaidDate = today, Note = "Đã chuyển khoản qua app ngân hàng", ReportedBy = pendingReporter ?? demoResidentUser!.Id });
        db.AddRange(invoices); db.AddRange(payments);

        // ---- Phản ánh ----
        var cats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.TicketCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        var seq = 0;
        Ticket T(Apartment? a, string cat, string title, string desc, TicketPriority pr, TicketStatus st, int hoursAgo, AppUser? assignee = null, TicketChannel ch = TicketChannel.App)
        {
            var created = nowUtc.AddHours(-hoursAgo);
            var t = new Ticket
            {
                ProjectId = srr.Id, Code = $"PA-SRR-{today:yyMM}-{++seq:0000}", ApartmentId = a?.Id, CategoryId = cats[cat], Title = title, Description = desc, Priority = pr, Status = st, Channel = ch,
                AssigneeId = assignee?.Id, DueAt = created + Modules.Helpdesk.TicketService.Sla(pr), CreatedAt = created,
                ReporterName = a is null ? null : residents.First(r => members.Any(m => m.ApartmentId == a.Id && m.ResidentId == r.Id && m.IsHouseholder)).FullName,
                ResolvedAt = st is TicketStatus.Resolved or TicketStatus.Closed ? created.AddHours(20) : null, ClosedAt = st == TicketStatus.Closed ? created.AddHours(30) : null,
                Resolution = st is TicketStatus.Resolved or TicketStatus.Closed ? "Đã thay gioăng và kiểm tra lại, không còn rò rỉ." : null, Rating = st == TicketStatus.Closed ? 5 : null
            };
            if (a is not null && a.Id == demoApt?.Id) t.ReporterUserId = demoResidentUser!.Id;
            db.Add(t);
            return t;
        }
        var srrApts = occupied.Where(a => a.ProjectId == srr.Id).ToList();
        T(demoApt, "NUOC", "Vòi nước bồn rửa bếp bị rò rỉ", "Vòi nước bồn rửa bếp rò rỉ liên tục từ tối qua, nhờ BQL cử kỹ thuật kiểm tra.", TicketPriority.Normal, TicketStatus.Closed, 24 * 9, kythuat);
        T(demoApt, "DIEN", "Đèn hành lang tầng trước căn hộ không sáng", "Hai bóng đèn hành lang gần cửa căn hộ bị tắt từ hôm qua.", TicketPriority.Normal, TicketStatus.Assigned, 20, kythuat2);
        T(srrApts[3], "TM", "Thang máy số 2 toà A kêu to khi chạy", "Thang máy số 2 phát tiếng kêu lạ khi qua tầng 3–4.", TicketPriority.High, TicketStatus.InProgress, 30, kythuat);
        T(srrApts[7], "VS", "Rác tầng hầm chưa được thu gom", "Khu tập kết rác hầm B1 có mùi, chưa được thu gom từ sáng.", TicketPriority.Normal, TicketStatus.New, 3);
        T(srrApts[11], "XD", "Trần nhà vệ sinh bị thấm nước", "Trần phòng vệ sinh có vết thấm loang, nghi do căn tầng trên.", TicketPriority.High, TicketStatus.New, 5);
        T(srrApts[15], "AN", "Người lạ phát tờ rơi trong hành lang", "Có người lạ phát tờ rơi quảng cáo trong hành lang tầng 4 lúc 9h sáng.", TicketPriority.Low, TicketStatus.Resolved, 50, null);
        T(null, "GX", "Barie cổng ra hầm xe B1 hoạt động chập chờn", "Bảo vệ ca đêm báo barie cổng ra hầm B1 lúc mở lúc không.", TicketPriority.Urgent, TicketStatus.InProgress, 6, kythuat2, TicketChannel.Internal);

        // ---- Tiện ích ----
        var bbq = new Amenity { ProjectId = srr.Id, Name = "Khu BBQ sân vườn", Location = "Tầng trệt, giữa toà A và B", OpenTime = new(9, 0), CloseTime = new(22, 0), SlotMinutes = 120, MaxSlotsPerBooking = 2, FeePerSlot = 200_000, Deposit = 500_000, RequiresApproval = true, MaxAdvanceDays = 21, Rules = "Dọn vệ sinh sau khi sử dụng. Không gây ồn sau 21h30. Tối đa 20 khách." };
        var tennis = new Amenity { ProjectId = srr.Id, Name = "Sân tennis", Location = "Tầng 5 khối đế", OpenTime = new(6, 0), CloseTime = new(21, 0), SlotMinutes = 60, MaxSlotsPerBooking = 2, FeePerSlot = 0, MaxAdvanceDays = 7, Rules = "Mang giày chuyên dụng. Mỗi căn tối đa 2 lượt đặt sắp tới." };
        var room = new Amenity { ProjectId = srr.Id, Name = "Phòng sinh hoạt cộng đồng", Location = "Tầng 1 toà B", OpenTime = new(8, 0), CloseTime = new(21, 0), SlotMinutes = 60, MaxSlotsPerBooking = 4, FeePerSlot = 100_000, RequiresApproval = true, MaxAdvanceDays = 30 };
        var gpkPool = new Amenity { ProjectId = gpk.Id, Name = "Phòng gym", Location = "Tầng 2 toà C", OpenTime = new(5, 30), CloseTime = new(21, 30), SlotMinutes = 60, MaxSlotsPerBooking = 1, MaxAdvanceDays = 3 };
        db.AddRange(bbq, tennis, room, gpkPool);
        DateTime Vn(int dayOffset, int hour) => VnTime.ToUtc(today.AddDays(dayOffset), new TimeOnly(hour, 0));
        if (demoApt is not null)
        {
            db.Add(new Booking { ProjectId = srr.Id, AmenityId = bbq.Id, ApartmentId = demoApt.Id, BookedByUserId = demoResidentUser!.Id, StartAt = Vn(3, 17), EndAt = Vn(3, 21), Guests = 12, Fee = 400_000, Status = BookingStatus.Pending, Note = "Tiệc sinh nhật con" });
            db.Add(new Booking { ProjectId = srr.Id, AmenityId = tennis.Id, ApartmentId = demoApt.Id, BookedByUserId = demoResidentUser.Id, StartAt = Vn(1, 6), EndAt = Vn(1, 7), Guests = 1, Status = BookingStatus.Approved });
        }
        db.Add(new Booking { ProjectId = srr.Id, AmenityId = room.Id, ApartmentId = srrApts[5].Id, StartAt = Vn(2, 18), EndAt = Vn(2, 20), Guests = 25, Fee = 200_000, Status = BookingStatus.Pending, Note = "Họp nhóm phụ huynh" });
        db.Add(new Booking { ProjectId = srr.Id, AmenityId = tennis.Id, ApartmentId = srrApts[9].Id, StartAt = Vn(1, 17), EndAt = Vn(1, 19), Guests = 3, Status = BookingStatus.Approved });

        // ---- Thông báo ----
        var ncats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.NoticeCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        db.Add(new Notice
        {
            ProjectId = srr.Id, Title = $"Tạm ngưng cấp nước toà A ngày {today.AddDays(4):dd/MM/yyyy}", CategoryId = ncats["CATDN"], BuildingIds = [bA.Id], IsPinned = true, RequireAck = true,
            Content = $"BQL thông báo tạm ngưng cấp nước toà A từ 8h00 đến 14h00 ngày {today.AddDays(4):dd/MM/yyyy} để vệ sinh bể chứa nước sinh hoạt định kỳ. Quý cư dân vui lòng chủ động trữ nước. Xin cảm ơn!",
            Status = NoticeStatus.Published, PublishedAt = nowUtc.AddHours(-20), ExpireOn = today.AddDays(5)
        });
        db.Add(new Notice
        {
            ProjectId = srr.Id, Title = $"Thông báo phí dịch vụ {Period.Text(lastPeriod)}", CategoryId = ncats["PHI"], Status = NoticeStatus.Published, PublishedAt = nowUtc.AddDays(-12),
            Content = "Hoá đơn phí quản lý, nước và gửi xe đã được gửi trên app. Quý cư dân có thể quét mã VietQR trên hoá đơn để thanh toán nhanh, nội dung chuyển khoản đã điền sẵn."
        });
        db.Add(new Notice
        {
            ProjectId = srr.Id, Title = "Diễn tập phòng cháy chữa cháy cuối tháng", CategoryId = ncats["ANTT"], Status = NoticeStatus.Draft,
            Content = "BQL phối hợp Cảnh sát PCCC tổ chức diễn tập. Thời gian và địa điểm sẽ thông báo cụ thể."
        });

        // ---- An ninh: khách & bưu phẩm ----
        var vp = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.VisitPurpose).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        if (demoApt is not null)
        {
            db.Add(new Visit { ProjectId = srr.Id, ApartmentId = demoApt.Id, VisitorName = "Trần Thị Hoa", Phone = "0912345678", GroupSize = 2, PurposeId = vp["THAM"], VisitDate = today, AccessCode = "HOA246", RegisteredByUserId = demoResidentUser!.Id });
            db.Add(new Visit { ProjectId = srr.Id, ApartmentId = demoApt.Id, VisitorName = "Cô Sáu (giúp việc)", PurposeId = vp["GV"], VisitDate = today.AddDays(-3), ValidUntil = today.AddDays(27), AccessCode = "GV6SAU", RegisteredByUserId = demoResidentUser.Id, Status = VisitStatus.CheckedOut, CheckInAt = nowUtc.AddDays(-1).AddHours(-8), CheckOutAt = nowUtc.AddDays(-1).AddHours(-4) });
            db.Add(new Parcel { ProjectId = srr.Id, ApartmentId = demoApt.Id, Carrier = "Giao Hàng Nhanh", TrackingNo = "GHN8KD72X1", Description = "Hộp nhỏ", ReceivedAt = nowUtc.AddHours(-2), Shelf = "K2" });
        }
        db.Add(new Visit { ProjectId = srr.Id, ApartmentId = srrApts[2].Id, VisitorName = "Công ty Điện lạnh Hoà Phát", Phone = "0283999888", GroupSize = 2, PurposeId = vp["SC"], VehiclePlate = "59C1-234.56", VisitDate = today, AccessCode = "DL7HP2", IsWalkIn = true, Status = VisitStatus.CheckedIn, CheckInAt = nowUtc.AddHours(-1), GuardId = baove.Id });
        db.Add(new Parcel { ProjectId = srr.Id, ApartmentId = srrApts[6].Id, Carrier = "Shopee Express", TrackingNo = "SPXVN0592718", ReceivedAt = nowUtc.AddHours(-5), Shelf = "K1" });

        // ---- Vận hành thiết bị ----
        var acats = await db.Set<CatalogItem>().Where(c => c.Category == CatalogCategory.AssetCategory).ToDictionaryAsync(c => c.Code, c => c.Id, ct);
        var vendor = new Partner { Code = "TMVN", Name = "Công ty Thang máy Việt Nam (mẫu)", Phone = "028 3888 9999" };
        db.Add(vendor);
        Asset A(string code, string name, string cat, Building? b, string loc, AssetStatus st = AssetStatus.Operating) =>
            new() { ProjectId = srr.Id, BuildingId = b?.Id, Code = code, Name = name, CategoryId = acats[cat], Location = loc, Status = st, InstalledOn = today.AddYears(-2), WarrantyUntil = today.AddMonths(4), VendorId = cat == "TM" ? vendor.Id : null };
        var tm1 = A("TM-A1", "Thang máy số 1 toà A", "TM", bA, "Sảnh toà A");
        var tm2 = A("TM-A2", "Thang máy số 2 toà A", "TM", bA, "Sảnh toà A", AssetStatus.UnderMaintenance);
        var tmb = A("TM-B1", "Thang máy toà B", "TM", bB, "Sảnh toà B");
        var mp = A("MP-01", "Máy phát điện dự phòng 500kVA", "MP", null, "Phòng kỹ thuật hầm B1");
        var bom = A("BOM-PCCC", "Bơm chữa cháy chính", "PCCC", null, "Phòng bơm hầm B1");
        var bc = A("BINH-NUOC", "Bể nước sinh hoạt mái toà A", "BOM", bA, "Mái toà A");
        db.AddRange(tm1, tm2, tmb, mp, bom, bc);
        db.AddRange(
            new MaintenancePlan { AssetId = tm1.Id, Title = "Bảo trì thang máy định kỳ", IntervalDays = 30, NextDueOn = today.AddDays(5), Checklist = "Kiểm tra cáp tải\nBôi trơn ray dẫn hướng\nThử phanh cứu hộ\nKiểm tra cửa tầng" },
            new MaintenancePlan { AssetId = tm2.Id, Title = "Bảo trì thang máy định kỳ", IntervalDays = 30, NextDueOn = today.AddDays(-2), Checklist = "Kiểm tra cáp tải\nBôi trơn ray dẫn hướng\nThử phanh cứu hộ" },
            new MaintenancePlan { AssetId = tmb.Id, Title = "Bảo trì thang máy định kỳ", IntervalDays = 30, NextDueOn = today.AddDays(12) },
            new MaintenancePlan { AssetId = mp.Id, Title = "Chạy thử máy phát không tải", IntervalDays = 7, NextDueOn = today.AddDays(1), Checklist = "Kiểm tra nhớt, nước làm mát\nChạy không tải 15 phút\nGhi giờ chạy" },
            new MaintenancePlan { AssetId = bom.Id, Title = "Kiểm tra hệ thống bơm PCCC", IntervalDays = 90, NextDueOn = today.AddDays(20) },
            new MaintenancePlan { AssetId = bc.Id, Title = "Vệ sinh bể nước sinh hoạt", IntervalDays = 180, NextDueOn = today.AddDays(4) });
        db.Add(new MaintenanceLog { AssetId = tm1.Id, PerformedOn = today.AddDays(-25), Kind = "Định kỳ", Content = "Bảo trì tháng: kiểm tra cáp, bôi trơn ray, thử phanh.", PerformedBy = vendor.Name, Cost = 2_500_000, Result = "Đạt" });
        db.Add(new MaintenanceLog { AssetId = mp.Id, PerformedOn = today.AddDays(-6), Kind = "Định kỳ", Content = "Chạy thử không tải 15 phút.", PerformedBy = kythuat.FullName, Result = "Đạt, 1.248 giờ chạy" });

        await db.SaveChangesAsync(ct);
        log.LogInformation("Đã tạo dữ liệu mẫu: 2 dự án, {Apts} căn hộ, {Res} cư dân, {Inv} hoá đơn.", apartments.Count, residents.Count, invoices.Count);
    }
}
