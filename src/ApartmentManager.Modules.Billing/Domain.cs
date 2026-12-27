using System.Text;
using System.Text.Json;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Billing;

/// <summary>Mã phí chuẩn. Phí gửi xe và tiện ích do phân hệ khác phát sinh, đơn giá xe lấy theo mã ở bảng giá.</summary>
public static class FeeCodes
{
    public const string Management = "MANAGEMENT";
    public const string Water = "WATER";
    public const string Electricity = "ELECTRICITY";
    public const string ParkingBicycle = "PARKING_BICYCLE";
    public const string ParkingMotorbike = "PARKING_MOTORBIKE";
    public const string ParkingEBike = "PARKING_EBIKE";
    public const string ParkingCar = "PARKING_CAR";
    public const string Amenity = "AMENITY";
    public const string Other = "OTHER";

    /// <summary>Mã phí có đơn giá cố định trong bảng giá dự án (nước tính theo bậc, tiện ích theo lượt).</summary>
    public static readonly (string Code, string Name, string Unit)[] Rated =
    [
        (Management, "Phí quản lý", "đ/m²/tháng"),
        (Electricity, "Điện", "đ/kWh"),
        (ParkingBicycle, "Gửi xe đạp", "đ/xe/tháng"),
        (ParkingMotorbike, "Gửi xe máy", "đ/xe/tháng"),
        (ParkingEBike, "Gửi xe điện", "đ/xe/tháng"),
        (ParkingCar, "Gửi ô tô", "đ/xe/tháng"),
    ];

    public static string NameOf(string code) => code switch
    {
        Water => "Nước", Amenity => "Tiện ích", Other => "Khác",
        _ => Rated.FirstOrDefault(r => r.Code == code).Name ?? code
    };
}

public sealed record WaterTier(decimal? UpToM3, decimal UnitPrice);

/// <summary>Bảng giá của một dự án.</summary>
public class FeeSchedule : Entity
{
    public Guid ProjectId { get; set; }
    /// <summary>Đơn giá theo mã phí (MANAGEMENT, ELECTRICITY, PARKING_*), lưu jsonb.</summary>
    public Dictionary<string, decimal> Rates { get; set; } = new();
    /// <summary>Bậc nước luỹ tiến (m³/căn/tháng); bậc cuối UpToM3 = null.</summary>
    public string WaterTiersJson { get; set; } = "[]";
    /// <summary>Hạn thanh toán: ngày trong tháng kế tiếp kỳ phí.</summary>
    public int DueDay { get; set; } = 15;
    /// <summary>Nội dung chuyển khoản bắt đầu bằng tiền tố này + mã hoá đơn rút gọn.</summary>
    public string TransferPrefix { get; set; } = "PQL";
    public string? InvoiceNote { get; set; }

    public List<WaterTier> WaterTiers
    {
        get => JsonSerializer.Deserialize<List<WaterTier>>(WaterTiersJson) ?? [];
        set => WaterTiersJson = JsonSerializer.Serialize(value);
    }

    public decimal Rate(string code) => Rates.TryGetValue(code, out var v) ? v : 0;

    public static List<WaterTier> DefaultWaterTiers() =>
    [
        new(10, 6_700), new(20, 7_900), new(30, 9_800), new(null, 17_500)
    ];
}

public enum MeterKind { Water = 0, Electricity = 1 }

[NotAudited]
public class MeterReading : Entity
{
    public Guid ProjectId { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public int Period { get; set; }
    public MeterKind Kind { get; set; }
    public decimal PreviousIndex { get; set; }
    public decimal CurrentIndex { get; set; }
    /// <summary>Thay đồng hồ: chỉ số cũ không nối tiếp, tiêu thụ = Current - Previous vẫn đúng vì Previous nhập tay.</summary>
    public bool MeterReplaced { get; set; }
    public string? Note { get; set; }
    public decimal Consumption => Math.Max(0, CurrentIndex - PreviousIndex);
}

public enum PeriodStatus { Draft = 0, Issued = 1, Closed = 2 }

public class BillingPeriod : Entity
{
    public Guid ProjectId { get; set; }
    public int Period { get; set; }
    public PeriodStatus Status { get; set; }
    public DateTime? GeneratedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
    public Guid? IssuedBy { get; set; }
}

public enum InvoiceStatus { Unpaid = 0, Partial = 1, Paid = 2, Cancelled = 3 }

public class Invoice : Entity
{
    public Guid ProjectId { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public int Period { get; set; }
    public string Code { get; set; } = "";
    /// <summary>Nội dung chuyển khoản cố định cho hoá đơn (không dấu, không ký tự đặc biệt).</summary>
    public string PaymentRef { get; set; } = "";
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateOnly DueDate { get; set; }
    public bool IsPublished { get; set; }
    public string? CancelReason { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public decimal Remaining => Status == InvoiceStatus.Cancelled ? 0 : Math.Max(0, Total - Paid);

    public void Recalculate()
    {
        Total = Lines.Sum(l => l.Amount);
        if (Status == InvoiceStatus.Cancelled) return;
        Status = Paid <= 0 ? InvoiceStatus.Unpaid : Paid >= Total ? InvoiceStatus.Paid : InvoiceStatus.Partial;
    }
}

public class InvoiceLine : Entity
{
    public Guid InvoiceId { get; set; }
    public string FeeCode { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string? SourceRef { get; set; }
    public int SortOrder { get; set; }
}

public enum PaymentMethod { BankTransfer = 0, Cash = 1, Card = 2 }
public enum PaymentStatus { PendingConfirm = 0, Confirmed = 1, Rejected = 2 }

public class Payment : Entity
{
    public Guid ProjectId { get; set; }
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; }
    public DateOnly PaidDate { get; set; }
    public string? Reference { get; set; }          // mã giao dịch ngân hàng / số phiếu thu
    public string? Note { get; set; }
    public Guid? ReportedBy { get; set; }           // cư dân báo đã chuyển khoản
    public Guid? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? RejectReason { get; set; }
}

public static class BillingModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<FeeSchedule>(e =>
        {
            e.ToTable("fee_schedules", "billing");
            e.HasIndex(x => x.ProjectId).IsUnique();
            e.Property(x => x.Rates).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, decimal>>(v, (JsonSerializerOptions?)null) ?? new(),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<Dictionary<string, decimal>>(
                    (a, b) => JsonSerializer.Serialize(a, (JsonSerializerOptions?)null) == JsonSerializer.Serialize(b, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null).GetHashCode(),
                    v => new Dictionary<string, decimal>(v)));
            e.Property(x => x.WaterTiersJson).HasColumnType("jsonb");
            e.Ignore(x => x.WaterTiers);
            e.Property(x => x.TransferPrefix).HasMaxLength(10);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<MeterReading>(e =>
        {
            e.ToTable("meter_readings", "billing");
            e.HasIndex(x => new { x.ApartmentId, x.Kind, x.Period }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.Period });
            e.Property(x => x.PreviousIndex).HasPrecision(12, 2);
            e.Property(x => x.CurrentIndex).HasPrecision(12, 2);
            e.Ignore(x => x.Consumption);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<BillingPeriod>(e =>
        {
            e.ToTable("billing_periods", "billing");
            e.HasIndex(x => new { x.ProjectId, x.Period }).IsUnique();
        });
        mb.Entity<Invoice>(e =>
        {
            e.ToTable("invoices", "billing");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.PaymentRef).IsUnique();
            e.HasIndex(x => new { x.ApartmentId, x.Period });
            e.HasIndex(x => new { x.ProjectId, x.Period, x.Status });
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.PaymentRef).HasMaxLength(25);
            e.Property(x => x.Total).HasPrecision(14, 0);
            e.Property(x => x.Paid).HasPrecision(14, 0);
            e.Ignore(x => x.Remaining);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<InvoiceLine>(e =>
        {
            e.ToTable("invoice_lines", "billing");
            e.Property(x => x.Quantity).HasPrecision(12, 2);
            e.Property(x => x.UnitPrice).HasPrecision(14, 2);
            e.Property(x => x.Amount).HasPrecision(14, 0);
        });
        mb.Entity<Payment>(e =>
        {
            e.ToTable("payments", "billing");
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.Property(x => x.Amount).HasPrecision(14, 0);
            e.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

/// <summary>
/// Mã VietQR (chuẩn EMVCo của NAPAS) để app ngân hàng quét ra đúng số tài khoản, số tiền và nội dung.
/// Tự sinh tại chỗ — không gọi dịch vụ ngoài.
/// </summary>
public static class VietQr
{
    public const string NapasGuid = "A000000727";

    public static string Build(string bankBin, string accountNo, decimal? amount, string? addInfo)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(bankBin ?? "", @"^\d{6}$")) throw new ArgumentException("BIN ngân hàng phải gồm 6 chữ số.");
        if (string.IsNullOrWhiteSpace(accountNo)) throw new ArgumentException("Thiếu số tài khoản.");
        var beneficiary = Tlv("00", bankBin!) + Tlv("01", accountNo.Trim());
        var merchant = Tlv("00", NapasGuid) + Tlv("01", beneficiary) + Tlv("02", "QRIBFTTA");
        var sb = new StringBuilder();
        sb.Append(Tlv("00", "01"));
        sb.Append(Tlv("01", amount is > 0 ? "12" : "11"));
        sb.Append(Tlv("38", merchant));
        sb.Append(Tlv("53", "704"));
        if (amount is > 0) sb.Append(Tlv("54", decimal.Round(amount.Value, 0).ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
        sb.Append(Tlv("58", "VN"));
        var info = CleanInfo(addInfo);
        if (info.Length > 0) sb.Append(Tlv("62", Tlv("08", info)));
        sb.Append("6304");
        sb.Append(Crc16(sb.ToString()).ToString("X4"));
        return sb.ToString();
    }

    private static string Tlv(string id, string value) => id + value.Length.ToString("00") + value;

    /// <summary>Nội dung chuyển khoản: bỏ dấu, chỉ giữ chữ, số và khoảng trắng, tối đa 25 ký tự.</summary>
    public static string CleanInfo(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = TextUtil.Normalize(s).ToUpperInvariant();
        var chars = t.Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ').ToArray();
        var r = System.Text.RegularExpressions.Regex.Replace(new string(chars), " +", " ").Trim();
        return r.Length > 25 ? r[..25].TrimEnd() : r;
    }

    /// <summary>CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF).</summary>
    public static ushort Crc16(string data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.UTF8.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }
}

/// <summary>Tính tiền nước theo bậc luỹ tiến.</summary>
public static class WaterCalculator
{
    public static List<(decimal Quantity, decimal UnitPrice)> Split(decimal consumption, IReadOnlyList<WaterTier> tiers)
    {
        var result = new List<(decimal, decimal)>();
        if (consumption <= 0 || tiers.Count == 0) return result;
        decimal lower = 0, left = consumption;
        foreach (var t in tiers)
        {
            var size = t.UpToM3 is { } up ? Math.Max(0, up - lower) : left;
            var q = Math.Min(left, size);
            if (q > 0) result.Add((q, t.UnitPrice));
            left -= q;
            if (t.UpToM3 is { } u) lower = u;
            if (left <= 0) break;
        }
        if (left > 0) result.Add((left, tiers[^1].UnitPrice));
        return result;
    }
}
