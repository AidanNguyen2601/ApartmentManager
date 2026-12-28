using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ApartmentManager.SharedKernel;
using Microsoft.Extensions.Options;

namespace ApartmentManager.Web.Push;

/// <summary>Cấu hình Firebase Cloud Messaging (mục <c>Push:Fcm</c>).</summary>
public sealed class FcmOptions
{
    /// <summary>Đường dẫn file khoá tài khoản dịch vụ (JSON tải ở Firebase Console › Project settings › Service accounts).</summary>
    public string? CredentialsFile { get; set; }
    /// <summary>Hoặc dán thẳng nội dung file JSON đó (biến môi trường).</summary>
    public string? CredentialsJson { get; set; }
    /// <summary>Địa chỉ API FCM (đổi được để kiểm thử).</summary>
    public string ApiBase { get; set; } = "https://fcm.googleapis.com";
}

/// <summary>
/// Gửi thông báo đẩy qua FCM HTTP v1 (Android + iOS). Tự lấy access token OAuth2 bằng khoá tài khoản dịch vụ (JWT RS256),
/// dịch tiêu đề / nội dung sang tiếng Anh cho máy đặt app tiếng Anh, trả về các mã máy không còn hợp lệ để xoá.
/// Chưa có khoá → <see cref="IsConfigured"/> = false, hệ thống chạy bình thường không có thông báo đẩy.
/// </summary>
public sealed class FcmPushSender : IPushSender
{
    public const string HttpClientName = "fcm";
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
    private const int MaxBody = 500;

    private readonly ServiceAccount? _account;
    private readonly FcmOptions _opt;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<FcmPushSender> _log;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpires;

    public FcmPushSender(IOptions<FcmOptions> opt, IHttpClientFactory http, ILogger<FcmPushSender> log)
    {
        _opt = opt.Value; _http = http; _log = log;
        _account = LoadAccount(_opt, log);
        if (_account is not null) log.LogInformation("Thông báo đẩy Firebase: bật (dự án {Project})", _account.ProjectId);
    }

    public bool IsConfigured => _account is not null;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushTarget> targets, PushMessage message, CancellationToken ct = default)
    {
        if (_account is null || targets.Count == 0) return [];
        var client = _http.CreateClient(HttpClientName);
        var invalid = new ConcurrentBag<string>();
        foreach (var group in targets.GroupBy(t => t.Lang == "en" ? "en" : "vi"))
        {
            var (title, body) = Translate(message, group.Key);
            await Parallel.ForEachAsync(group, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (t, c) =>
            {
                if (await SendOneAsync(client, t.Token, title, body, message, c)) invalid.Add(t.Token);
            });
        }
        return invalid.Distinct().ToList();
    }

    /// <summary>Gửi tới một máy. Trả về true nếu mã máy không còn hợp lệ (cần xoá).</summary>
    private async Task<bool> SendOneAsync(HttpClient client, string token, string title, string body, PushMessage m, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var data = new JsonObject();
            if (!string.IsNullOrEmpty(m.Link)) data["link"] = m.Link;
            if (!string.IsNullOrEmpty(m.Module)) data["module"] = m.Module;
            var payload = new JsonObject
            {
                ["message"] = new JsonObject
                {
                    ["token"] = token,
                    ["notification"] = new JsonObject { ["title"] = title, ["body"] = body },
                    ["data"] = data,
                    ["android"] = new JsonObject { ["priority"] = "HIGH", ["notification"] = new JsonObject { ["sound"] = "default" } },
                    ["apns"] = new JsonObject { ["payload"] = new JsonObject { ["aps"] = new JsonObject { ["sound"] = "default" } } },
                },
            };
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_opt.ApiBase.TrimEnd('/')}/v1/projects/{_account!.ProjectId}/messages:send")
            {
                Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync(client, attempt > 0, ct));
            using var res = await client.SendAsync(req, ct);
            if (res.IsSuccessStatusCode) return false;

            var text = await res.Content.ReadAsStringAsync(ct);
            if (res.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) continue;   // access token hết hạn → lấy lại một lần
            if (IsInvalidToken(res.StatusCode, text)) return true;
            _log.LogWarning("FCM trả lỗi {Status}: {Body}", (int)res.StatusCode, text.Length > 300 ? text[..300] : text);
            return false;
        }
        return false;
    }

    /// <summary>Mã máy hỏng: app đã gỡ / mã hết hạn (UNREGISTERED), mã sai định dạng, hoặc mã thuộc dự án Firebase khác.</summary>
    public static bool IsInvalidToken(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.NotFound => true,
        HttpStatusCode.Forbidden => body.Contains("SENDER_ID_MISMATCH", StringComparison.Ordinal),
        HttpStatusCode.BadRequest => body.Contains("registration token", StringComparison.OrdinalIgnoreCase),
        _ => body.Contains("UNREGISTERED", StringComparison.Ordinal),
    };

    private static (string Title, string Body) Translate(PushMessage m, string lang)
    {
        string body = m.Body.Length > MaxBody ? m.Body[..MaxBody] + "…" : m.Body;
        if (lang != "en") return (m.Title, body);
        var (c, u) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(Localization.L10n.English);
            return (Localization.L10n.T(m.Title), Localization.L10n.T(body));
        }
        finally { CultureInfo.CurrentCulture = c; CultureInfo.CurrentUICulture = u; }
    }

    private async Task<string> GetAccessTokenAsync(HttpClient client, bool forceRefresh, CancellationToken ct)
    {
        if (!forceRefresh && _accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpires) return _accessToken;
        await _tokenLock.WaitAsync(ct);
        try
        {
            if (!forceRefresh && _accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpires) return _accessToken;
            var now = DateTimeOffset.UtcNow;
            var assertion = CreateAssertion(_account!, now);
            using var res = await client.PostAsync(_account!.TokenUri, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = assertion,
            }), ct);
            var text = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"Không lấy được access token Firebase ({(int)res.StatusCode}): {text}");
            using var doc = JsonDocument.Parse(text);
            _accessToken = doc.RootElement.GetProperty("access_token").GetString()!;
            var seconds = doc.RootElement.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3600;
            _accessTokenExpires = now.AddSeconds(Math.Max(60, seconds - 120));
            return _accessToken;
        }
        finally { _tokenLock.Release(); }
    }

    /// <summary>JWT ký RS256 bằng khoá riêng của tài khoản dịch vụ, đổi lấy access token OAuth2 (hiệu lực 1 giờ).</summary>
    public static string CreateAssertion(ServiceAccount a, DateTimeOffset now)
    {
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var header = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        var iat = now.ToUnixTimeSeconds();
        var claims = B64(JsonSerializer.SerializeToUtf8Bytes(new { iss = a.ClientEmail, scope = Scope, aud = a.TokenUri, iat, exp = iat + 3600 }));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(a.PrivateKey);
        var signature = rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{header}.{claims}.{B64(signature)}";
    }

    public static ServiceAccount? LoadAccount(FcmOptions o, ILogger log)
    {
        string? json = o.CredentialsJson;
        if (string.IsNullOrWhiteSpace(json) && !string.IsNullOrWhiteSpace(o.CredentialsFile))
        {
            if (!File.Exists(o.CredentialsFile)) { log.LogInformation("Chưa có file khoá Firebase {File}: tắt thông báo đẩy", o.CredentialsFile); return null; }
            json = File.ReadAllText(o.CredentialsFile);
        }
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            string Get(string name) => r.TryGetProperty(name, out var v) && v.GetString() is { Length: > 0 } s ? s : throw new InvalidOperationException($"thiếu \"{name}\"");
            var a = new ServiceAccount(Get("project_id"), Get("client_email"), Get("private_key"),
                r.TryGetProperty("token_uri", out var t) && t.GetString() is { Length: > 0 } uri ? uri : "https://oauth2.googleapis.com/token");
            using (var rsa = RSA.Create()) rsa.ImportFromPem(a.PrivateKey);   // kiểm tra khoá đọc được
            return a;
        }
        catch (Exception ex)
        {
            log.LogError("File khoá Firebase không hợp lệ ({Error}): tắt thông báo đẩy", ex.Message);
            return null;
        }
    }
}

/// <summary>Thông tin cần dùng trong file khoá tài khoản dịch vụ Firebase.</summary>
public sealed record ServiceAccount(string ProjectId, string ClientEmail, string PrivateKey, string TokenUri);
