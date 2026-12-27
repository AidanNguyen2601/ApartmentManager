using ApartmentManager.Infrastructure;
using ApartmentManager.Modules.Billing;
using ApartmentManager.SharedKernel;

namespace ApartmentManager.Tests;

public class UnitTests
{
    [Theory]
    [InlineData("Nguyễn Hoàng Minh", "nguyen hoang minh")]
    [InlineData("  Đặng Thị Thu  ", "dang thi thu")]
    [InlineData(null, "")]
    public void Normalize_bo_dau_tieng_viet(string? input, string expected) => Assert.Equal(expected, TextUtil.Normalize(input));

    [Theory]
    [InlineData("abc", false)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("Matkhau1", true)]
    public void PasswordPolicy(string pwd, bool ok)
    {
        var ex = Record.Exception(() => Modules.Core.Application.PasswordPolicy.Validate(pwd));
        Assert.Equal(ok, ex is null);
    }

    [Fact]
    public void Pbkdf2_hash_va_kiem_tra()
    {
        var h = new Pbkdf2PasswordHasher();
        var hash = h.Hash("Demo@2026");
        Assert.True(h.Verify(hash, "Demo@2026"));
        Assert.False(h.Verify(hash, "demo@2026"));
        Assert.NotEqual(hash, h.Hash("Demo@2026"));
    }

    [Fact]
    public void Crc16_ccitt_false_dung_gia_tri_chuan() => Assert.Equal(0x29B1, VietQr.Crc16("123456789"));

    [Fact]
    public void VietQr_dung_cau_truc_EMVCo_va_CRC()
    {
        var p = VietQr.Build("970436", "0011001234567", 1_234_000, "SRR2612ABC123");
        Assert.StartsWith("000201010212", p);                                  // phiên bản 01, QR động (có số tiền)
        Assert.Contains("38", p);
        Assert.Contains("0010A000000727", p);                                  // GUID NAPAS
        Assert.Contains("01270006970436011300110012345670208QRIBFTTA", p);     // BIN + số TK + dịch vụ chuyển nhanh đến TK
        Assert.Contains("5303704", p);                                         // VND
        Assert.Contains("54071234000", p);                                     // số tiền
        Assert.Contains("5802VN", p);
        Assert.Contains("62170813SRR2612ABC123", p);                           // nội dung chuyển khoản
        var body = p[..^4];
        Assert.EndsWith("6304", body);
        Assert.Equal(VietQr.Crc16(body).ToString("X4"), p[^4..]);
    }

    [Fact]
    public void VietQr_khong_so_tien_la_QR_tinh() => Assert.StartsWith("000201010211", VietQr.Build("970422", "123456", null, null));

    [Theory]
    [InlineData("Phí quản lý tháng 12/2026 - căn A-12.05", "PHI QUAN LY THANG 122026")]
    [InlineData("đóng tiền", "DONG TIEN")]
    public void Noi_dung_chuyen_khoan_khong_dau_toi_da_25_ky_tu(string input, string expected) => Assert.Equal(expected, VietQr.CleanInfo(input));

    [Fact]
    public void Nuoc_bac_thang()
    {
        var tiers = FeeSchedule.DefaultWaterTiers(); // 10 / 20 / 30 / ∞
        Assert.Equal([(10m, 6_700m), (10m, 7_900m), (5m, 9_800m)], WaterCalculator.Split(25, tiers));
        Assert.Equal([(8m, 6_700m)], WaterCalculator.Split(8, tiers));
        var big = WaterCalculator.Split(42.5m, tiers);
        Assert.Equal(42.5m, big.Sum(x => x.Quantity));
        Assert.Equal((12.5m, 17_500m), big[^1]);
        Assert.Empty(WaterCalculator.Split(0, tiers));
    }

    [Fact]
    public void Ky_phi_yyyyMM()
    {
        Assert.Equal(202612, Period.Of(new DateOnly(2026, 12, 24)));
        Assert.Equal(202611, Period.Previous(202612));
        Assert.Equal(202512, Period.Previous(202601));
        Assert.Equal(new DateOnly(2026, 2, 28), Period.End(202602));
        Assert.Equal("12/2026", Period.Text(202612));
    }

    [Fact]
    public void Che_so_giay_to() => Assert.Equal("••••••••5678", TextUtil.Mask("079012345678"));
}
