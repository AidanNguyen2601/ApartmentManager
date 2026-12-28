using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using ApartmentManager.Web.Push;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ApartmentManager.Tests;

/// <summary>Thông báo đẩy: đăng ký thiết bị, đưa vào hàng đợi khi có thông báo, gửi Firebase (máy chủ giả), dọn mã máy hỏng.</summary>
[Collection("db")]
public class PushTests(DbFixture fx)
{
    private const string Resident = "0901234567";

    /// <summary>Bên gửi giả: ghi lại các lượt gửi, báo những mã trong <see cref="Dead"/> là hỏng.</summary>
    private sealed class FakeSender : IPushSender
    {
        public bool IsConfigured { get; init; } = true;
        public HashSet<string> Dead { get; } = [];
        public List<(IReadOnlyList<PushTarget> Targets, PushMessage Message)> Sent { get; } = [];
        public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushTarget> targets, PushMessage message, CancellationToken ct = default)
        {
            Sent.Add((targets, message));
            return Task.FromResult<IReadOnlyList<string>>(targets.Select(t => t.Token).Where(Dead.Contains).ToList());
        }
    }

    private async Task<List<DeviceToken>> DevicesOfAsync(Guid userId)
    {
        await using var db = fx.Get<IAppDbFactory>().Create();
        return await db.Set<DeviceToken>().AsNoTracking().Where(d => d.UserId == userId).OrderBy(d => d.Token).ToListAsync();
    }

    [Fact]
    public async Task Dang_ky_cap_nhat_va_huy_thiet_bi()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var uid = await fx.As(Resident);
        var devices = fx.Get<DeviceService>();
        var token = "tok-" + Guid.NewGuid().ToString("N");

        await devices.RegisterAsync(token, "android", "vi");
        await devices.RegisterAsync(token, "ANDROID", "en-US");   // mở lại app sau khi đổi ngôn ngữ: cập nhật, không nhân bản
        var d = Assert.Single(await DevicesOfAsync(uid), x => x.Token == token);
        Assert.Equal(("android", "en"), (d.Platform, d.Lang));

        await Assert.ThrowsAsync<ValidationException>(() => devices.RegisterAsync("  ", "ios", "vi"));
        await Assert.ThrowsAsync<ValidationException>(() => devices.RegisterAsync(new string('x', DeviceService.MaxTokenLength + 1), "ios", "vi"));

        // Máy đó đăng nhập tài khoản cư dân khác → chuyển sang người mới
        await using (var db = fx.Get<IAppDbFactory>().Create())
        {
            var other = await db.Set<AppUser>().Where(u => u.Kind == UserKind.Resident && u.UserName != Resident).Select(u => u.UserName).FirstAsync();
            var otherId = await fx.As(other);
            await fx.Get<DeviceService>().RegisterAsync(token, "ios", "vi");
            Assert.Contains(await DevicesOfAsync(otherId), x => x.Token == token && x.Platform == "ios");
            Assert.DoesNotContain(await DevicesOfAsync(uid), x => x.Token == token);

            // Người cũ không huỷ được máy đã thuộc người khác; chủ máy đăng xuất thì huỷ
            await fx.As(Resident);
            await fx.Get<DeviceService>().UnregisterAsync(token);
            Assert.Contains(await DevicesOfAsync(otherId), x => x.Token == token);
            await fx.As(other);
            await fx.Get<DeviceService>().UnregisterAsync(token);
            Assert.DoesNotContain(await DevicesOfAsync(otherId), x => x.Token == token);
        }
    }

    [Fact]
    public async Task Thong_bao_moi_vao_hang_doi_day_khi_da_cau_hinh()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var uid = await fx.As(Resident);
        var dbf = fx.Get<IAppDbFactory>();
        var email = fx.Get<IEmailSender>();

        var queue = new PushQueue();
        var on = new NotificationService(dbf, email, new FakeSender(), queue, NullLogger<NotificationService>.Instance);
        await on.NotifyAsync([uid, uid], "Hoá đơn", "Có hoá đơn mới", "app://invoice/1", "billing");
        Assert.True(queue.Reader.TryRead(out var job));
        Assert.Equal([uid], job!.UserIds);
        Assert.Equal(new PushMessage("Hoá đơn", "Có hoá đơn mới", "app://invoice/1", "billing"), job.Message);

        // Thông báo trùng khoá (nhắc việc lặp lại) không đẩy lần nữa
        var key = "push-test-" + Guid.NewGuid();
        await on.NotifyAsync([uid], "Nhắc", "Nhắc lần 1", dedupKey: key);
        Assert.True(queue.Reader.TryRead(out _));
        await on.NotifyAsync([uid], "Nhắc", "Nhắc lần 2", dedupKey: key);
        Assert.False(queue.Reader.TryRead(out _));

        // Chưa cấu hình Firebase: vẫn lưu thông báo trong app, không đưa vào hàng đợi
        var off = new NotificationService(dbf, email, new FakeSender { IsConfigured = false }, queue, NullLogger<NotificationService>.Instance);
        await off.NotifyAsync([uid], "Hoá đơn", "Không đẩy");
        Assert.False(queue.Reader.TryRead(out _));
        await using var db = dbf.Create();
        Assert.True(await db.Set<Notification>().AnyAsync(n => n.UserId == uid && n.Message == "Không đẩy"));
    }

    [Fact]
    public async Task Gui_toi_moi_may_va_xoa_ma_hong()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var uid = await fx.As(Resident);
        var (good, dead) = ("good-" + Guid.NewGuid().ToString("N"), "dead-" + Guid.NewGuid().ToString("N"));
        await fx.Get<DeviceService>().RegisterAsync(good, "android", "en");
        await fx.Get<DeviceService>().RegisterAsync(dead, "ios", "vi");

        var sender = new FakeSender();
        sender.Dead.Add(dead);
        var delivery = new PushDelivery(fx.Get<IAppDbFactory>(), sender, NullLogger<PushDelivery>.Instance);
        await delivery.DeliverAsync(new PushJob([uid], new PushMessage("Tiêu đề", "Nội dung", null, null)));

        var (targets, _) = Assert.Single(sender.Sent);
        Assert.Contains(new PushTarget(good, "en"), targets);
        Assert.Contains(new PushTarget(dead, "vi"), targets);
        var left = await DevicesOfAsync(uid);
        Assert.Contains(left, d => d.Token == good);
        Assert.DoesNotContain(left, d => d.Token == dead);

        // Tài khoản bị khoá: không gửi
        await using (var db = fx.Get<IAppDbFactory>().Create())
            await db.Set<AppUser>().Where(u => u.Id == uid).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        try
        {
            await delivery.DeliverAsync(new PushJob([uid], new PushMessage("Tiêu đề", "Nội dung", null, null)));
            Assert.Single(sender.Sent);
        }
        finally
        {
            await using var db = fx.Get<IAppDbFactory>().Create();
            await db.Set<AppUser>().Where(u => u.Id == uid).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, true));
            await db.Set<DeviceToken>().Where(d => d.Token == good).ExecuteDeleteAsync();
        }
    }

    // ---------------- Firebase (máy chủ giả, không cần mạng) ----------------

    private sealed class FakeFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>Giả lập máy chủ OAuth của Google và API FCM.</summary>
    private sealed class FakeFirebase(RSA publicKey) : HttpMessageHandler
    {
        public int TokenRequests;
        public ConcurrentBag<(string Auth, JsonNode Body)> Messages { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            if (req.RequestUri!.Host == "oauth.test")
            {
                Interlocked.Increment(ref TokenRequests);
                var form = await req.Content!.ReadAsStringAsync(ct);
                var assertion = Uri.UnescapeDataString(form.Split('&').Single(p => p.StartsWith("assertion=")).Split('=')[1]);
                var parts = assertion.Split('.');
                static byte[] B64(string s) => Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/').PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
                var ok = publicKey.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), B64(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                var claims = JsonNode.Parse(B64(parts[1]))!;
                if (!ok || (string?)claims["scope"] != "https://www.googleapis.com/auth/firebase.messaging" || (string?)claims["iss"] != "push@test.iam.gserviceaccount.com")
                    return new HttpResponseMessage(HttpStatusCode.BadRequest);
                return Json(HttpStatusCode.OK, """{"access_token":"at-123","expires_in":3600}""");
            }
            Assert.Equal("https://fcm.test/v1/projects/demo-project/messages:send", req.RequestUri.ToString());
            var body = JsonNode.Parse(await req.Content!.ReadAsStringAsync(ct))!;
            Messages.Add((req.Headers.Authorization!.ToString(), body));
            return (string?)body["message"]!["token"] == "dead"
                ? Json(HttpStatusCode.NotFound, """{"error":{"code":404,"status":"NOT_FOUND","details":[{"errorCode":"UNREGISTERED"}]}}""")
                : Json(HttpStatusCode.OK, """{"name":"projects/demo-project/messages/1"}""");
        }

        private static HttpResponseMessage Json(HttpStatusCode code, string json) => new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    [Fact]
    public async Task Firebase_gui_dung_ngon_ngu_va_bao_ma_hong()
    {
        using var rsa = RSA.Create(2048);
        var credentials = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["type"] = "service_account",
            ["project_id"] = "demo-project",
            ["client_email"] = "push@test.iam.gserviceaccount.com",
            ["private_key"] = rsa.ExportPkcs8PrivateKeyPem(),
            ["token_uri"] = "https://oauth.test/token",
        });
        var firebase = new FakeFirebase(rsa);
        var sender = new FcmPushSender(Options.Create(new FcmOptions { CredentialsJson = credentials, ApiBase = "https://fcm.test" }),
            new FakeFactory(firebase), NullLogger<FcmPushSender>.Instance);
        Assert.True(sender.IsConfigured);

        var invalid = await sender.SendAsync([new("vi-1", "vi"), new("en-1", "en"), new("dead", "vi")],
            new PushMessage("Hoá đơn", "Mật khẩu", "app://invoice/1", "billing"));

        Assert.Equal(["dead"], invalid);
        Assert.Equal(1, firebase.TokenRequests);   // access token dùng lại cho cả lượt
        var byToken = firebase.Messages.ToDictionary(m => (string)m.Body["message"]!["token"]!, m => m);
        Assert.All(byToken.Values, m => Assert.Equal("Bearer at-123", m.Auth));
        Assert.Equal("Hoá đơn", (string?)byToken["vi-1"].Body["message"]!["notification"]!["title"]);
        Assert.Equal("Invoices", (string?)byToken["en-1"].Body["message"]!["notification"]!["title"]);
        Assert.Equal("Password", (string?)byToken["en-1"].Body["message"]!["notification"]!["body"]);
        Assert.Equal("app://invoice/1", (string?)byToken["en-1"].Body["message"]!["data"]!["link"]);
        Assert.Equal("billing", (string?)byToken["vi-1"].Body["message"]!["data"]!["module"]);
    }

    [Fact]
    public void Firebase_chua_cau_hinh_thi_tat()
    {
        FcmPushSender Make(FcmOptions o) => new(Options.Create(o), new FakeFactory(new HttpClientHandler()), NullLogger<FcmPushSender>.Instance);
        Assert.False(Make(new FcmOptions()).IsConfigured);
        Assert.False(Make(new FcmOptions { CredentialsFile = Path.Combine(Path.GetTempPath(), "khong-co-" + Guid.NewGuid() + ".json") }).IsConfigured);
        Assert.False(Make(new FcmOptions { CredentialsJson = """{"project_id":"x"}""" }).IsConfigured);
        Assert.False(Make(new FcmOptions { CredentialsJson = "không phải JSON" }).IsConfigured);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"error":{"status":"NOT_FOUND","details":[{"errorCode":"UNREGISTERED"}]}}""", true)]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"message":"The registration token is not a valid FCM registration token"}}""", true)]
    [InlineData(HttpStatusCode.Forbidden, """{"error":{"details":[{"errorCode":"SENDER_ID_MISMATCH"}]}}""", true)]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"message":"Invalid JSON payload"}}""", false)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":{"status":"INTERNAL"}}""", false)]
    [InlineData(HttpStatusCode.TooManyRequests, """{"error":{"status":"RESOURCE_EXHAUSTED"}}""", false)]
    public void Nhan_dien_ma_may_hong(HttpStatusCode status, string body, bool invalid) => Assert.Equal(invalid, FcmPushSender.IsInvalidToken(status, body));
}
