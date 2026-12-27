using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Billing;

public sealed record ScheduleView(Guid ProjectId, Dictionary<string, decimal> Rates, List<WaterTier> WaterTiers, int DueDay, string TransferPrefix, string? InvoiceNote);
public sealed record MeterRow(Guid ApartmentId, string ApartmentCode, string BuildingName, decimal PreviousIndex, decimal? CurrentIndex, bool MeterReplaced, string? Note);
public sealed record PeriodView(Guid? Id, int Period, PeriodStatus Status, int InvoiceCount, decimal Total, decimal Paid, DateTime? IssuedAt, int WaterRead, int ElectricRead, int ApartmentsBillable);
public sealed record InvoiceListItem(Guid Id, string Code, int Period, Guid ApartmentId, string ApartmentCode, string BuildingName, decimal Total, decimal Paid,
    InvoiceStatus Status, DateOnly DueDate, bool IsPublished, bool HasPendingPayment);
public sealed record InvoiceLineView(string FeeCode, string Description, decimal Quantity, decimal UnitPrice, decimal Amount);
public sealed record PaymentView(Guid Id, Guid InvoiceId, string InvoiceCode, string ApartmentCode, decimal Amount, PaymentMethod Method, PaymentStatus Status,
    DateOnly PaidDate, string? Reference, string? Note, DateTime CreatedAt, string? ReportedByName, string? ConfirmedByName, string? RejectReason);
public sealed record InvoiceDetail(Guid Id, string Code, int Period, Guid ApartmentId, string ApartmentCode, string BuildingName, string ProjectName, decimal Area,
    decimal Total, decimal Paid, decimal Remaining, InvoiceStatus Status, DateOnly DueDate, bool IsPublished, string PaymentRef, string? CancelReason,
    List<InvoiceLineView> Lines, List<PaymentView> Payments, string? Note);
public sealed record PaymentQr(string Payload, string BankName, string AccountNo, string AccountName, decimal Amount, string Content);
public sealed record DebtRow(Guid ApartmentId, string ApartmentCode, string BuildingName, int InvoiceCount, decimal Remaining, DateOnly OldestDue);
public sealed record GenerateResult(int Invoices, int Skipped, decimal Total, List<string> Warnings);

public sealed class BillingService(IAppDbFactory dbf, ICurrentUser me, IClock clock, IEnumerable<IBillableSource> sources,
    INotificationService notify, IResidentAccess residents, IDirectory directory)
{
    public static string StatusName(InvoiceStatus s) => s switch
    {
        InvoiceStatus.Unpaid => "Chưa thanh toán", InvoiceStatus.Partial => "Thanh toán một phần", InvoiceStatus.Paid => "Đã thanh toán", _ => "Đã huỷ"
    };
    public static string PeriodStatusName(PeriodStatus s) => s switch { PeriodStatus.Draft => "Nháp", PeriodStatus.Issued => "Đã phát hành", _ => "Đã khoá sổ" };
    public static string MethodName(PaymentMethod m) => m switch { PaymentMethod.BankTransfer => "Chuyển khoản", PaymentMethod.Cash => "Tiền mặt", _ => "Thẻ" };
    public static string PaymentStatusName(PaymentStatus s) => s switch { PaymentStatus.PendingConfirm => "Chờ xác nhận", PaymentStatus.Confirmed => "Đã xác nhận", _ => "Từ chối" };

    // ------------------------------ Bảng giá ------------------------------
    public async Task<ScheduleView> GetScheduleAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.BillingView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var s = await db.Set<FeeSchedule>().AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == pid, ct)
                ?? new FeeSchedule { ProjectId = pid, WaterTiers = FeeSchedule.DefaultWaterTiers() };
        return new ScheduleView(pid, new Dictionary<string, decimal>(s.Rates), s.WaterTiers, s.DueDay, s.TransferPrefix, s.InvoiceNote);
    }

    public async Task SaveScheduleAsync(ScheduleView m, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingManage);
        var pid = me.RequireProject();
        var tiers = m.WaterTiers.OrderBy(t => t.UpToM3 ?? decimal.MaxValue).ToList();
        var prefix = VietQr.CleanInfo(m.TransferPrefix).Replace(" ", "");
        new Guard()
            .Require(m.DueDay is >= 1 and <= 28, "DueDay", "Hạn thanh toán từ ngày 1 đến 28.")
            .Require(m.Rates.Values.All(v => v >= 0), "Rates", "Đơn giá không được âm.")
            .Require(tiers.Count > 0 && tiers[^1].UpToM3 is null, "WaterTiers", "Bậc nước cuối cùng phải để trống mức 'đến' (không giới hạn).")
            .Require(tiers.Count(t => t.UpToM3 is null) == 1, "WaterTiers", "Chỉ một bậc nước không giới hạn.")
            .Require(tiers.All(t => t.UnitPrice >= 0 && (t.UpToM3 is null || t.UpToM3 > 0)), "WaterTiers", "Mức bậc nước và đơn giá phải dương.")
            .Require(prefix.Length is >= 2 and <= 6, "TransferPrefix", "Tiền tố chuyển khoản 2–6 ký tự chữ/số.")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        var s = await db.Set<FeeSchedule>().FirstOrDefaultAsync(x => x.ProjectId == pid, ct);
        if (s is null) { s = new FeeSchedule { ProjectId = pid }; db.Set<FeeSchedule>().Add(s); }
        s.Rates = m.Rates.Where(r => FeeCodes.Rated.Any(x => x.Code == r.Key)).ToDictionary(r => r.Key, r => r.Value);
        s.WaterTiers = tiers; s.DueDay = m.DueDay; s.TransferPrefix = prefix; s.InvoiceNote = TextUtil.Trim(m.InvoiceNote);
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------ Chỉ số đồng hồ ------------------------------
    private static IQueryable<Apartment> Billable(IAppDb db, Guid pid, int period)
    {
        var end = Period.End(period);
        return db.Set<Apartment>().Where(a => a.ProjectId == pid && ((a.HandoverDate != null && a.HandoverDate <= end) || a.Status != ApartmentStatus.Vacant));
    }

    public async Task<List<MeterRow>> MeterSheetAsync(int period, MeterKind kind, Guid? buildingId, CancellationToken ct = default)
    {
        me.Require(Permissions.MeterRecord);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var apts = await Billable(db, pid, period).InBuildings(me).Where(a => buildingId == null || a.BuildingId == buildingId)
            .OrderBy(a => a.Building!.SortOrder).ThenBy(a => a.Code)
            .Select(a => new { a.Id, a.Code, Building = a.Building!.Name }).ToListAsync(ct);
        var ids = apts.Select(a => a.Id).ToList();
        var current = await db.Set<MeterReading>().AsNoTracking().Where(r => ids.Contains(r.ApartmentId) && r.Kind == kind && r.Period == period)
            .ToDictionaryAsync(r => r.ApartmentId, ct);
        var last = await db.Set<MeterReading>().AsNoTracking().Where(r => ids.Contains(r.ApartmentId) && r.Kind == kind && r.Period < period)
            .GroupBy(r => r.ApartmentId).Select(g => g.OrderByDescending(r => r.Period).First()).ToDictionaryAsync(r => r.ApartmentId, r => r.CurrentIndex, ct);
        return apts.Select(a => current.TryGetValue(a.Id, out var r)
            ? new MeterRow(a.Id, a.Code, a.Building, r.PreviousIndex, r.CurrentIndex, r.MeterReplaced, r.Note)
            : new MeterRow(a.Id, a.Code, a.Building, last.GetValueOrDefault(a.Id), null, false, null)).ToList();
    }

    public async Task<int> SaveReadingsAsync(int period, MeterKind kind, IEnumerable<MeterRow> rows, CancellationToken ct = default)
    {
        me.Require(Permissions.MeterRecord);
        var pid = me.RequireProject();
        var list = rows.Where(r => r.CurrentIndex is not null).ToList();
        var bad = list.Where(r => r.CurrentIndex < r.PreviousIndex && !r.MeterReplaced).Select(r => r.ApartmentCode).ToList();
        if (bad.Count > 0) throw new ValidationException($"Chỉ số mới nhỏ hơn chỉ số cũ: {string.Join(", ", bad.Take(10))}. Đánh dấu 'Thay đồng hồ' nếu đúng.");
        if (list.Any(r => r.PreviousIndex < 0 || r.CurrentIndex < 0)) throw new ValidationException("Chỉ số không được âm.");
        await using var db = dbf.Create();
        await EnsureEditableAsync(db, pid, period, ct);
        var ids = list.Select(r => r.ApartmentId).ToList();
        if (await db.Set<Apartment>().InBuildings(me).CountAsync(a => ids.Contains(a.Id) && a.ProjectId == pid, ct) != ids.Distinct().Count()) throw new ForbiddenException(DataScope.OutOfScope);
        var existing = await db.Set<MeterReading>().Where(r => ids.Contains(r.ApartmentId) && r.Kind == kind && r.Period == period).ToDictionaryAsync(r => r.ApartmentId, ct);
        foreach (var r in list)
        {
            if (!existing.TryGetValue(r.ApartmentId, out var e))
            {
                e = new MeterReading { ProjectId = pid, ApartmentId = r.ApartmentId, Period = period, Kind = kind };
                db.Set<MeterReading>().Add(e);
            }
            e.PreviousIndex = r.PreviousIndex; e.CurrentIndex = r.CurrentIndex!.Value; e.MeterReplaced = r.MeterReplaced; e.Note = TextUtil.Trim(r.Note);
        }
        await db.SaveChangesAsync(ct);
        return list.Count;
    }

    private static async Task<BillingPeriod?> EnsureEditableAsync(IAppDb db, Guid pid, int period, CancellationToken ct)
    {
        var p = await db.Set<BillingPeriod>().FirstOrDefaultAsync(x => x.ProjectId == pid && x.Period == period, ct);
        if (p is { Status: not PeriodStatus.Draft }) throw new AppException($"Kỳ {Period.Text(period)} đã phát hành, không sửa được chỉ số / hoá đơn.");
        return p;
    }

    // ------------------------------ Kỳ phí & lập hoá đơn ------------------------------
    public async Task<List<PeriodView>> PeriodsAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.BillingView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var periods = await db.Set<BillingPeriod>().AsNoTracking().Where(p => p.ProjectId == pid).ToListAsync(ct);
        var cur = Period.Of(clock.Today);
        var keys = periods.Select(p => p.Period).Append(cur).Append(Period.Previous(cur)).Distinct().OrderByDescending(x => x).ToList();
        var inv = await db.Set<Invoice>().AsNoTracking().Where(i => i.ProjectId == pid && keys.Contains(i.Period) && i.Status != InvoiceStatus.Cancelled)
            .GroupBy(i => i.Period).Select(g => new { g.Key, Count = g.Count(), Total = g.Sum(i => i.Total), Paid = g.Sum(i => i.Paid) }).ToDictionaryAsync(x => x.Key, ct);
        var reads = await db.Set<MeterReading>().AsNoTracking().Where(r => r.ProjectId == pid && keys.Contains(r.Period))
            .GroupBy(r => new { r.Period, r.Kind }).Select(g => new { g.Key.Period, g.Key.Kind, Count = g.Count() }).ToListAsync(ct);
        var result = new List<PeriodView>();
        foreach (var k in keys)
        {
            var p = periods.FirstOrDefault(x => x.Period == k);
            var i = inv.GetValueOrDefault(k);
            var billable = await Billable(db, pid, k).CountAsync(ct);
            result.Add(new PeriodView(p?.Id, k, p?.Status ?? PeriodStatus.Draft, i?.Count ?? 0, i?.Total ?? 0, i?.Paid ?? 0, p?.IssuedAt,
                reads.Where(r => r.Period == k && r.Kind == MeterKind.Water).Sum(r => r.Count),
                reads.Where(r => r.Period == k && r.Kind == MeterKind.Electricity).Sum(r => r.Count), billable));
        }
        return result;
    }

    /// <summary>Lập (hoặc lập lại) hoá đơn nháp cho kỳ: phí quản lý, nước bậc thang, điện, phí từ phân hệ khác (xe, tiện ích).</summary>
    public async Task<GenerateResult> GenerateAsync(int period, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingManage);
        var pid = me.RequireProject();
        me.RequireAllBuildings();
        await using var db = dbf.Create();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var bp = await EnsureEditableAsync(db, pid, period, ct);
        if (bp is null) { bp = new BillingPeriod { ProjectId = pid, Period = period }; db.Set<BillingPeriod>().Add(bp); }
        var schedule = await db.Set<FeeSchedule>().AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == pid, ct)
                       ?? throw new AppException("Chưa thiết lập bảng giá cho dự án (Phí & hoá đơn › Bảng giá).");
        var project = await db.Set<Project>().AsNoTracking().FirstAsync(p => p.Id == pid, ct);
        var warnings = new List<string>();

        await db.Set<Invoice>().Where(i => i.ProjectId == pid && i.Period == period).ExecuteDeleteAsync(ct);

        var apts = await Billable(db, pid, period).AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct);
        var readings = await db.Set<MeterReading>().AsNoTracking().Where(r => r.ProjectId == pid && r.Period == period).ToListAsync(ct);
        var charges = new List<BillableCharge>();
        foreach (var s in sources) charges.AddRange(await s.GetChargesAsync(db, pid, period, ct));
        var byApt = charges.ToLookup(c => c.ApartmentId);
        var tiers = schedule.WaterTiers;
        var due = Period.Start(period).AddMonths(1);
        due = new DateOnly(due.Year, due.Month, Math.Min(schedule.DueDay, DateTime.DaysInMonth(due.Year, due.Month)));
        var missingWater = 0; var missingElectric = 0; var skipped = 0; decimal total = 0;
        var invoices = new List<Invoice>();

        foreach (var a in apts)
        {
            var inv = new Invoice
            {
                ProjectId = pid, ApartmentId = a.Id, Period = period, DueDate = due,
                Code = $"{project.Code}-{period}-{a.Code}", PaymentRef = NewPaymentRef(schedule.TransferPrefix, period)
            };
            var order = 0;
            void Add(string code, string desc, decimal qty, decimal price, string? src = null)
            {
                var amount = Math.Round(qty * price, 0, MidpointRounding.AwayFromZero);
                if (amount <= 0) return;
                inv.Lines.Add(new InvoiceLine { InvoiceId = inv.Id, FeeCode = code, Description = desc, Quantity = qty, UnitPrice = price, Amount = amount, SourceRef = src, SortOrder = order++ });
            }

            Add(FeeCodes.Management, $"Phí quản lý {Period.Text(period)} ({a.Area:0.##} m²)", a.Area, schedule.Rate(FeeCodes.Management));

            var water = readings.FirstOrDefault(r => r.ApartmentId == a.Id && r.Kind == MeterKind.Water);
            if (water is null) missingWater++;
            else
            {
                var parts = WaterCalculator.Split(water.Consumption, tiers);
                for (var i = 0; i < parts.Count; i++)
                    Add(FeeCodes.Water, parts.Count == 1 ? $"Nước ({water.PreviousIndex:0.##} → {water.CurrentIndex:0.##})" : $"Nước bậc {i + 1}{(i == 0 ? $" ({water.PreviousIndex:0.##} → {water.CurrentIndex:0.##})" : "")}",
                        parts[i].Quantity, parts[i].UnitPrice, water.Id.ToString());
            }

            var power = readings.FirstOrDefault(r => r.ApartmentId == a.Id && r.Kind == MeterKind.Electricity);
            if (power is null) missingElectric++;
            else Add(FeeCodes.Electricity, $"Điện ({power.PreviousIndex:0.##} → {power.CurrentIndex:0.##})", power.Consumption, schedule.Rate(FeeCodes.Electricity), power.Id.ToString());

            foreach (var c in byApt[a.Id])
            {
                var price = c.UnitPrice > 0 ? c.UnitPrice : schedule.Rate(c.FeeCode);
                Add(c.FeeCode, c.Description, c.Quantity, price, c.SourceRef);
            }

            if (inv.Lines.Count == 0) { skipped++; continue; }
            inv.Recalculate();
            total += inv.Total;
            invoices.Add(inv);
        }

        db.Set<Invoice>().AddRange(invoices);
        bp.GeneratedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (schedule.Rate(FeeCodes.Management) <= 0) warnings.Add("Đơn giá phí quản lý đang bằng 0.");
        if (missingWater > 0) warnings.Add($"{missingWater} căn chưa có chỉ số nước kỳ này.");
        if (missingElectric > 0 && schedule.Rate(FeeCodes.Electricity) > 0) warnings.Add($"{missingElectric} căn chưa có chỉ số điện kỳ này.");
        if (string.IsNullOrEmpty(project.BankAccountNo) || string.IsNullOrEmpty(project.BankBin)) warnings.Add("Dự án chưa khai báo tài khoản ngân hàng — cư dân sẽ không có mã VietQR.");
        return new GenerateResult(invoices.Count, skipped, total, warnings);
    }

    private static string NewPaymentRef(string prefix, int period)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rnd = string.Create(6, 0, (s, _) => { for (var i = 0; i < s.Length; i++) s[i] = chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(chars.Length)]; });
        return $"{prefix}{period % 10000:0000}{rnd}";
    }

    /// <summary>Phát hành kỳ: cư dân thấy hoá đơn trên app và nhận thông báo.</summary>
    public async Task<int> IssueAsync(int period, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingIssue);
        var pid = me.RequireProject();
        me.RequireAllBuildings();
        await using var db = dbf.Create();
        var bp = await db.Set<BillingPeriod>().FirstOrDefaultAsync(x => x.ProjectId == pid && x.Period == period, ct) ?? throw new AppException("Kỳ này chưa lập hoá đơn.");
        if (bp.Status != PeriodStatus.Draft) throw new AppException("Kỳ đã phát hành.");
        var invoices = await db.Set<Invoice>().Where(i => i.ProjectId == pid && i.Period == period && i.Status != InvoiceStatus.Cancelled).ToListAsync(ct);
        if (invoices.Count == 0) throw new AppException("Kỳ này chưa có hoá đơn nào.");
        foreach (var i in invoices) i.IsPublished = true;
        bp.Status = PeriodStatus.Issued; bp.IssuedAt = DateTime.UtcNow; bp.IssuedBy = me.UserId;
        await db.SaveChangesAsync(ct);

        foreach (var i in invoices)
        {
            var users = await residents.UserIdsOfApartmentsAsync([i.ApartmentId], ct);
            if (users.Count > 0)
                await notify.NotifyAsync(users, $"Thông báo phí {Period.Text(period)}",
                    $"Hoá đơn {i.Code}: {i.Total:N0} đ, hạn thanh toán {i.DueDate:dd/MM/yyyy}.", $"app://invoice/{i.Id}", "billing", $"invoice-issued-{i.Id}", ct: ct);
        }
        return invoices.Count;
    }

    public async Task ClosePeriodAsync(int period, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingIssue);
        var pid = me.RequireProject();
        me.RequireAllBuildings();
        await using var db = dbf.Create();
        var bp = await db.Set<BillingPeriod>().FirstOrDefaultAsync(x => x.ProjectId == pid && x.Period == period, ct) ?? throw new NotFoundException("kỳ phí");
        if (bp.Status != PeriodStatus.Issued) throw new AppException("Chỉ khoá sổ kỳ đã phát hành.");
        bp.Status = PeriodStatus.Closed;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------ Hoá đơn ------------------------------
    public async Task<PagedResult<InvoiceListItem>> InvoicesAsync(int? period, InvoiceStatus? status, Guid? buildingId, string? search, bool overdueOnly, int page, int pageSize = 30, Guid? apartmentId = null, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Invoice>().AsNoTracking().Where(i => i.ProjectId == pid).InScope(db, me, i => i.ApartmentId);
        if (apartmentId is { } aid) q = q.Where(i => i.ApartmentId == aid);
        if (period is { } p) q = q.Where(i => i.Period == p);
        if (status is { } s) q = q.Where(i => i.Status == s);
        if (buildingId is { } b) q = q.Where(i => i.Apartment!.BuildingId == b);
        if (overdueOnly) { var today = clock.Today; q = q.Where(i => i.IsPublished && i.DueDate < today && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial)); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = $"%{search.Trim()}%";
            q = q.Where(i => EF.Functions.ILike(i.Code, t) || EF.Functions.ILike(i.Apartment!.Code, t) || EF.Functions.ILike(i.PaymentRef, t));
        }
        return await q.OrderByDescending(i => i.Period).ThenBy(i => i.Apartment!.Code)
            .Select(i => new InvoiceListItem(i.Id, i.Code, i.Period, i.ApartmentId, i.Apartment!.Code, i.Apartment.Building!.Name, i.Total, i.Paid, i.Status, i.DueDate, i.IsPublished,
                db.Set<Payment>().Any(x => x.InvoiceId == i.Id && x.Status == PaymentStatus.PendingConfirm)))
            .ToPagedAsync(page, pageSize, ct);
    }

    private async Task<Invoice> LoadAccessibleAsync(IAppDb db, Guid id, CancellationToken ct)
    {
        var inv = await db.Set<Invoice>().AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("hoá đơn");
        if (me.IsResident)
        {
            if (!inv.IsPublished || !(await residents.MyApartmentIdsAsync(ct)).Contains(inv.ApartmentId)) throw new NotFoundException("hoá đơn");
        }
        else
        {
            me.Require(Permissions.BillingView);
            if (!me.CanAccessProject(inv.ProjectId)) throw new ForbiddenException();
            if (inv.ProjectId == me.ProjectId) await db.EnsureApartmentAsync(me, inv.ApartmentId, ct);
        }
        return inv;
    }

    public async Task<InvoiceDetail> GetInvoiceAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var i = await LoadAccessibleAsync(db, id, ct);
        var apt = await db.Set<Apartment>().AsNoTracking().Where(a => a.Id == i.ApartmentId)
            .Select(a => new { a.Code, Building = a.Building!.Name, a.Area }).FirstAsync(ct);
        var project = await db.Set<Project>().AsNoTracking().Where(p => p.Id == i.ProjectId).Select(p => p.Name).FirstAsync(ct);
        var lines = await db.Set<InvoiceLine>().AsNoTracking().Where(l => l.InvoiceId == id).OrderBy(l => l.SortOrder)
            .Select(l => new InvoiceLineView(l.FeeCode, l.Description, l.Quantity, l.UnitPrice, l.Amount)).ToListAsync(ct);
        var payments = await PaymentsQuery(db, db.Set<Payment>().AsNoTracking().Where(p => p.InvoiceId == id)).ToListAsync(ct);
        var note = await db.Set<FeeSchedule>().AsNoTracking().Where(s => s.ProjectId == i.ProjectId).Select(s => s.InvoiceNote).FirstOrDefaultAsync(ct);
        return new InvoiceDetail(i.Id, i.Code, i.Period, i.ApartmentId, apt.Code, apt.Building, project, apt.Area, i.Total, i.Paid, i.Remaining, i.Status, i.DueDate,
            i.IsPublished, i.PaymentRef, i.CancelReason, lines, payments, note);
    }

    public async Task<PaymentQr?> PaymentQrAsync(Guid invoiceId, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var i = await LoadAccessibleAsync(db, invoiceId, ct);
        if (i.Remaining <= 0) return null;
        var p = await db.Set<Project>().AsNoTracking().FirstAsync(x => x.Id == i.ProjectId, ct);
        if (string.IsNullOrEmpty(p.BankBin) || string.IsNullOrEmpty(p.BankAccountNo)) return null;
        return new PaymentQr(VietQr.Build(p.BankBin, p.BankAccountNo, i.Remaining, i.PaymentRef), p.BankName ?? "", p.BankAccountNo, p.BankAccountName ?? "", i.Remaining, i.PaymentRef);
    }

    public async Task CancelInvoiceAsync(Guid id, string reason, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingIssue);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Nhập lý do huỷ.");
        await using var db = dbf.Create();
        var i = await db.Set<Invoice>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("hoá đơn");
        if (i.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, i.ApartmentId, ct);
        if (i.Paid > 0) throw new AppException("Hoá đơn đã có thanh toán, không huỷ được.");
        if (await db.Set<Payment>().AnyAsync(p => p.InvoiceId == id && p.Status == PaymentStatus.PendingConfirm, ct)) throw new AppException("Hoá đơn đang có khoản chờ xác nhận.");
        i.Status = InvoiceStatus.Cancelled; i.CancelReason = reason.Trim();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Thêm khoản phí phát sinh vào hoá đơn (trước khi thanh toán đủ).</summary>
    public async Task AddLineAsync(Guid invoiceId, string description, decimal amount, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingManage);
        if (string.IsNullOrWhiteSpace(description) || amount == 0) throw new ValidationException("Nhập nội dung và số tiền.");
        await using var db = dbf.Create();
        var i = await db.Set<Invoice>().Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == invoiceId, ct) ?? throw new NotFoundException("hoá đơn");
        if (i.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, i.ApartmentId, ct);
        if (i.Status is InvoiceStatus.Cancelled or InvoiceStatus.Paid) throw new AppException("Hoá đơn đã thanh toán đủ hoặc đã huỷ.");
        if (i.Total + amount < i.Paid) throw new ValidationException("Giảm trừ vượt quá phần chưa thanh toán.");
        i.Lines.Add(new InvoiceLine { InvoiceId = i.Id, FeeCode = amount > 0 ? FeeCodes.Other : "DISCOUNT", Description = description.Trim(), Quantity = 1, UnitPrice = amount,
            Amount = Math.Round(amount, 0), SortOrder = i.Lines.Count == 0 ? 0 : i.Lines.Max(l => l.SortOrder) + 1 });
        i.Total = i.Lines.Sum(l => l.Amount);
        i.Status = i.Paid <= 0 ? InvoiceStatus.Unpaid : i.Paid >= i.Total ? InvoiceStatus.Paid : InvoiceStatus.Partial;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------ Thanh toán ------------------------------
    private static IQueryable<PaymentView> PaymentsQuery(IAppDb db, IQueryable<Payment> q) => q
        .OrderByDescending(p => p.CreatedAt)
        .Select(p => new PaymentView(p.Id, p.InvoiceId, p.Invoice!.Code, p.Invoice.Apartment!.Code, p.Amount, p.Method, p.Status, p.PaidDate, p.Reference, p.Note, p.CreatedAt,
            db.Set<AppUser>().Where(u => u.Id == p.ReportedBy).Select(u => u.FullName).FirstOrDefault(),
            db.Set<AppUser>().Where(u => u.Id == p.ConfirmedBy).Select(u => u.FullName).FirstOrDefault(), p.RejectReason));

    public async Task<PagedResult<PaymentView>> PaymentsAsync(PaymentStatus? status, int? period, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Payment>().AsNoTracking().Where(p => p.ProjectId == pid).InScope(db, me, p => p.Invoice!.ApartmentId);
        if (status is { } s) q = q.Where(p => p.Status == s);
        if (period is { } per) q = q.Where(p => p.Invoice!.Period == per);
        if (!string.IsNullOrWhiteSpace(search)) { var t = $"%{search.Trim()}%"; q = q.Where(p => EF.Functions.ILike(p.Invoice!.Code, t) || EF.Functions.ILike(p.Invoice.Apartment!.Code, t) || (p.Reference != null && EF.Functions.ILike(p.Reference, t))); }
        return await PaymentsQuery(db, q).ToPagedAsync(page, pageSize, ct);
    }

    /// <summary>Kế toán ghi nhận thu (tiền mặt / chuyển khoản đã thấy trên sao kê) — xác nhận ngay.</summary>
    public async Task RecordPaymentAsync(Guid invoiceId, decimal amount, PaymentMethod method, DateOnly paidDate, string? reference, string? note, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingCollect);
        await using var db = dbf.Create();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var i = await db.Set<Invoice>().FirstOrDefaultAsync(x => x.Id == invoiceId, ct) ?? throw new NotFoundException("hoá đơn");
        if (i.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, i.ApartmentId, ct);
        ValidateAmount(i, amount);
        if (paidDate > clock.Today) throw new ValidationException("Ngày thu không được sau hôm nay.");
        db.Set<Payment>().Add(new Payment
        {
            ProjectId = i.ProjectId, InvoiceId = i.Id, Amount = amount, Method = method, Status = PaymentStatus.Confirmed, PaidDate = paidDate,
            Reference = TextUtil.Trim(reference), Note = TextUtil.Trim(note), ConfirmedBy = me.UserId, ConfirmedAt = DateTime.UtcNow
        });
        Apply(i, amount);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyPaidAsync(i, amount, ct);
    }

    private static void ValidateAmount(Invoice i, decimal amount)
    {
        if (i.Status == InvoiceStatus.Cancelled) throw new AppException("Hoá đơn đã huỷ.");
        if (!i.IsPublished) throw new AppException("Hoá đơn chưa phát hành.");
        if (amount <= 0) throw new ValidationException("Số tiền phải lớn hơn 0.");
        if (amount > i.Remaining) throw new ValidationException($"Số tiền vượt số còn phải thu ({i.Remaining:N0} đ).");
    }

    private static void Apply(Invoice i, decimal amount)
    {
        i.Paid += amount;
        i.Status = i.Paid >= i.Total ? InvoiceStatus.Paid : InvoiceStatus.Partial;
    }

    private async Task NotifyPaidAsync(Invoice i, decimal amount, CancellationToken ct)
    {
        var users = await residents.UserIdsOfApartmentsAsync([i.ApartmentId], ct);
        if (users.Count > 0)
            await notify.NotifyAsync(users, "Đã nhận thanh toán", $"BQL đã nhận {amount:N0} đ cho hoá đơn {i.Code}." + (i.Status == InvoiceStatus.Paid ? " Hoá đơn đã thanh toán đủ." : $" Còn lại {i.Remaining:N0} đ."),
                $"app://invoice/{i.Id}", "billing", ct: ct);
    }

    /// <summary>Cư dân báo đã chuyển khoản; kế toán đối chiếu sao kê rồi xác nhận.</summary>
    public async Task<Guid> ReportTransferAsync(Guid invoiceId, decimal amount, string? reference, string? note, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        var view = await LoadAccessibleAsync(db, invoiceId, ct);
        if (!me.IsResident) throw new ForbiddenException("Chức năng dành cho cư dân.");
        var i = await db.Set<Invoice>().FirstAsync(x => x.Id == view.Id, ct);
        ValidateAmount(i, amount);
        var pending = await db.Set<Payment>().Where(p => p.InvoiceId == i.Id && p.Status == PaymentStatus.PendingConfirm).SumAsync(p => p.Amount, ct);
        if (pending + amount > i.Remaining) throw new ValidationException("Đã có khoản báo chuyển khoản đang chờ BQL xác nhận cho hoá đơn này.");
        var p = new Payment
        {
            ProjectId = i.ProjectId, InvoiceId = i.Id, Amount = amount, Method = PaymentMethod.BankTransfer, Status = PaymentStatus.PendingConfirm,
            PaidDate = clock.Today, Reference = TextUtil.Trim(reference), Note = TextUtil.Trim(note), ReportedBy = uid
        };
        db.Set<Payment>().Add(p);
        await db.SaveChangesAsync(ct);
        var staff = await directory.StaffWithPermissionAsync(i.ProjectId, Permissions.BillingCollect, ct);
        await notify.NotifyAsync(staff, "Cư dân báo đã chuyển khoản", $"{i.Code}: {amount:N0} đ — cần đối chiếu sao kê và xác nhận.", "/billing/payments", "billing", ct: ct);
        return p.Id;
    }

    public async Task ConfirmPaymentAsync(Guid paymentId, string? bankReference, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingCollect);
        await using var db = dbf.Create();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var p = await db.Set<Payment>().Include(x => x.Invoice).FirstOrDefaultAsync(x => x.Id == paymentId, ct) ?? throw new NotFoundException("khoản thanh toán");
        if (p.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, p.Invoice!.ApartmentId, ct);
        if (p.Status != PaymentStatus.PendingConfirm) throw new AppException("Khoản này đã được xử lý.");
        var i = p.Invoice!;
        ValidateAmount(i, p.Amount);
        p.Status = PaymentStatus.Confirmed; p.ConfirmedBy = me.UserId; p.ConfirmedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(bankReference)) p.Reference = bankReference.Trim();
        Apply(i, p.Amount);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyPaidAsync(i, p.Amount, ct);
    }

    public async Task RejectPaymentAsync(Guid paymentId, string reason, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingCollect);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Nhập lý do từ chối.");
        await using var db = dbf.Create();
        var p = await db.Set<Payment>().Include(x => x.Invoice).FirstOrDefaultAsync(x => x.Id == paymentId, ct) ?? throw new NotFoundException("khoản thanh toán");
        if (p.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, p.Invoice!.ApartmentId, ct);
        if (p.Status != PaymentStatus.PendingConfirm) throw new AppException("Khoản này đã được xử lý.");
        p.Status = PaymentStatus.Rejected; p.RejectReason = reason.Trim(); p.ConfirmedBy = me.UserId; p.ConfirmedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        if (p.ReportedBy is { } u)
            await notify.NotifyAsync([u], "Chưa xác nhận được chuyển khoản", $"Hoá đơn {p.Invoice!.Code}: {p.RejectReason}", $"app://invoice/{p.InvoiceId}", "billing", ct: ct);
    }

    // ------------------------------ Công nợ ------------------------------
    public async Task<List<DebtRow>> DebtsAsync(Guid? buildingId, CancellationToken ct = default)
    {
        me.Require(Permissions.BillingView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var groups = await db.Set<Invoice>().AsNoTracking().InScope(db, me, i => i.ApartmentId)
            .Where(i => i.ProjectId == pid && i.IsPublished && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial) && (buildingId == null || i.Apartment!.BuildingId == buildingId))
            .GroupBy(i => i.ApartmentId)
            .Select(g => new { ApartmentId = g.Key, Count = g.Count(), Remaining = g.Sum(i => i.Total - i.Paid), Oldest = g.Min(i => i.DueDate) }).ToListAsync(ct);
        var ids = groups.Select(g => g.ApartmentId).ToList();
        var apts = await db.Set<Apartment>().AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.Code, Building = a.Building!.Name }).ToDictionaryAsync(a => a.Id, ct);
        return groups.Select(g => new DebtRow(g.ApartmentId, apts[g.ApartmentId].Code, apts[g.ApartmentId].Building, g.Count, g.Remaining, g.Oldest))
            .OrderByDescending(d => d.Remaining).ToList();
    }

    // ------------------------------ Cư dân ------------------------------
    public async Task<List<InvoiceListItem>> MyInvoicesAsync(Guid apartmentId, CancellationToken ct = default)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        await using var db = dbf.Create();
        return await db.Set<Invoice>().AsNoTracking().Where(i => i.ApartmentId == apartmentId && i.IsPublished && i.Status != InvoiceStatus.Cancelled)
            .OrderByDescending(i => i.Period).Take(36)
            .Select(i => new InvoiceListItem(i.Id, i.Code, i.Period, i.ApartmentId, i.Apartment!.Code, i.Apartment.Building!.Name, i.Total, i.Paid, i.Status, i.DueDate, true,
                db.Set<Payment>().Any(x => x.InvoiceId == i.Id && x.Status == PaymentStatus.PendingConfirm)))
            .ToListAsync(ct);
    }
}

/// <summary>Nhắc cư dân hoá đơn quá hạn (mỗi hoá đơn tối đa một lần mỗi tuần).</summary>
internal sealed class OverdueInvoiceJob(IAppDbFactory dbf, IClock clock, INotificationService notify, IResidentAccess access) : IScheduledJob
{
    public string Name => "Nhắc hoá đơn quá hạn";
    public TimeSpan Interval => TimeSpan.FromHours(6);

    public async Task RunAsync(CancellationToken ct)
    {
        var today = clock.Today;
        await using var db = dbf.Create();
        var overdue = await db.Set<Invoice>().AsNoTracking()
            .Where(i => i.IsPublished && i.DueDate < today && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial))
            .Select(i => new { i.Id, i.ApartmentId, i.Code, i.Total, i.Paid, i.DueDate }).Take(2000).ToListAsync(ct);
        if (overdue.Count == 0) return;
        var week = System.Globalization.ISOWeek.GetWeekOfYear(today.ToDateTime(TimeOnly.MinValue));
        foreach (var o in overdue)
        {
            var users = await access.UserIdsOfApartmentsAsync([o.ApartmentId], ct);
            if (users.Count == 0) continue;
            await notify.NotifyAsync(users, "Hoá đơn quá hạn", $"Hoá đơn {o.Code} còn {o.Total - o.Paid:N0} đ, đã quá hạn từ {o.DueDate:dd/MM/yyyy}. Vui lòng thanh toán.",
                $"app://invoice/{o.Id}", "billing", $"overdue-{o.Id}-{today.Year}w{week}", ct: ct);
        }
    }
}

internal sealed class BillingDashboard(IAppDbFactory dbf, IClock clock, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        await using var db = dbf.Create();
        var today = clock.Today;
        var pending = await db.Set<Payment>().InScope(db, me, p => p.Invoice!.ApartmentId).CountAsync(p => p.ProjectId == projectId && p.Status == PaymentStatus.PendingConfirm, ct);
        var overdue = await db.Set<Invoice>().InScope(db, me, i => i.ApartmentId).CountAsync(i => i.ProjectId == projectId && i.IsPublished && i.DueDate < today && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Partial), ct);
        return
        [
            new("billing", "Chuyển khoản chờ xác nhận", pending, "/billing/payments", pending > 0 ? "warning" : "info"),
            new("billing", "Hoá đơn quá hạn", overdue, "/billing/invoices?overdue=true", overdue > 0 ? "error" : "info"),
        ];
    }
}

public static class BillingModule
{
    public static IServiceCollection AddBillingModule(this IServiceCollection s)
    {
        s.AddScoped<BillingService>();
        s.AddScoped<IScheduledJob, OverdueInvoiceJob>();
        s.AddScoped<IDashboardContributor, BillingDashboard>();
        return s;
    }
}
