using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using ApartmentManager.SharedKernel;
using ApartmentManager.Web.Security;
using QRCoder;

namespace ApartmentManager.Web.Api;

public sealed record LoginRequest(string UserName, string Password);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record ReportTransferRequest(decimal Amount, string? Reference, string? Note);
public sealed record NewTicketRequest(Guid ApartmentId, Guid? CategoryId, string Title, string Description, string? Location, TicketPriority Priority = TicketPriority.Normal);
public sealed record CommentRequest(string Content);
public sealed record RateRequest(int Rating, string? Comment);
public sealed record BookingRequest(Guid AmenityId, Guid ApartmentId, DateOnly Date, TimeOnly Start, int Slots, int Guests, string? Note);
public sealed record ReadNoticeRequest(bool Acknowledge);
public sealed record DeviceRequest(string Token, string? Platform);
public sealed record VisitRequest(Guid ApartmentId, string VisitorName, string? Phone, int GroupSize, string? VehiclePlate, Guid? PurposeId, string? Note,
    DateOnly VisitDate, DateOnly? ValidUntil);
public sealed record HomeSummary(MyApartment Apartment, decimal Outstanding, int UnpaidInvoices, int OpenTickets, int UnreadNotices, int PendingParcels,
    int UpcomingBookings, int UnreadNotifications);

/// <summary>REST API /api/v1 cho app Cư dân (Flutter, JWT Bearer). Tài liệu OpenAPI: /api/openapi/v1.json</summary>
public static class MobileApi
{
    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").WithTags("App cư dân");

        // ---------------- Tài khoản ----------------
        api.MapPost("/auth/login", async (LoginRequest r, AuthService auth, JwtTokenService jwt) =>
        {
            var u = await auth.LoginAsync(ResidentService.NormalizePhone(r.UserName) ?? "", r.Password, UserKind.Resident);
            var (token, exp) = jwt.Create(u);
            return Results.Ok(new { token, expiresAt = exp, user = new { u.Id, u.UserName, u.FullName, u.Email, u.Phone, u.MustChangePassword } });
        }).AllowAnonymous();

        // Mọi API còn lại: chỉ tài khoản cư dân
        var g = api.MapGroup("").RequireAuthorization().AddEndpointFilter(async (ctx, next) =>
        {
            var me = ctx.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            return me.IsResident ? await next(ctx) : Results.Json(new { message = T("API dành cho tài khoản cư dân.") }, statusCode: 403);
        });

        g.MapGet("/me", async (ICurrentUser me, AuthService auth) =>
        {
            var u = await auth.GetSessionAsync(me.RequireUserId()) ?? throw new NotFoundException("tài khoản");
            return new { u.Id, u.UserName, u.FullName, u.Email, u.Phone, u.MustChangePassword };
        });
        g.MapPost("/me/password", async (ChangePasswordRequest r, ICurrentUser me, AuthService auth) =>
        {
            await auth.ChangePasswordAsync(me.RequireUserId(), r.CurrentPassword, r.NewPassword);
            return Results.Ok(new { message = T("Đã đổi mật khẩu. Vui lòng đăng nhập lại.") });
        });

        // ---------------- Căn hộ & trang chủ ----------------
        g.MapGet("/apartments", (ResidentService s) => s.MyApartmentsAsync());
        g.MapGet("/apartments/{aid:guid}/home", async (Guid aid, ResidentService res, BillingService bill, TicketService tickets, NoticeService notices,
            SecurityService sec, AmenityService amen, MyNotifications notif, CancellationToken ct) =>
        {
            var apt = (await res.MyApartmentsAsync(ct)).FirstOrDefault(a => a.ApartmentId == aid) ?? throw new ForbiddenException();
            var inv = await bill.MyInvoicesAsync(aid, ct);
            var unpaid = inv.Where(i => i.Status is InvoiceStatus.Unpaid or InvoiceStatus.Partial).ToList();
            var t = await tickets.MyTicketsAsync(aid, ct);
            var n = await notices.ForResidentAsync(aid, ct);
            var p = await sec.MyParcelsAsync(aid, ct);
            var b = await amen.MyBookingsAsync(aid, ct);
            var now = DateTime.UtcNow.AddHours(7);
            return new HomeSummary(apt, unpaid.Sum(i => i.Total - i.Paid), unpaid.Count,
                t.Count(x => x.Status is TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Resolved),
                n.Count(x => !x.Read), p.Count(x => x.Status == ParcelStatus.Received),
                b.Count(x => x.EndLocal > now && x.Status is BookingStatus.Pending or BookingStatus.Approved), await notif.UnreadCountAsync(ct));
        });
        g.MapGet("/apartments/{aid:guid}/household", async (Guid aid, ResidentService s) =>
        {
            var (members, vehicles) = await s.MyHouseholdAsync(aid);
            return new
            {
                members = members.Select(m => new { m.FullName, role = ResidentService.RoleName(m.Role), m.IsHouseholder, m.MoveInDate, m.HasAppAccount }),
                vehicles = vehicles.Select(v => new { type = ResidentService.VehicleName(v.Type), v.Plate, v.Brand, v.Color, v.CardNo, status = v.Status.ToString(), v.StartDate })
            };
        });

        // ---------------- Hoá đơn & thanh toán ----------------
        g.MapGet("/apartments/{aid:guid}/invoices", (Guid aid, BillingService s) => s.MyInvoicesAsync(aid));
        g.MapGet("/invoices/{id:guid}", (Guid id, BillingService s) => s.GetInvoiceAsync(id));
        g.MapGet("/invoices/{id:guid}/qr", async (Guid id, BillingService s) =>
            await s.PaymentQrAsync(id) is { } qr ? Results.Ok(qr) : Results.Json(new { message = T("Hoá đơn đã thanh toán hoặc BQL chưa khai báo tài khoản nhận tiền.") }, statusCode: 404));
        g.MapGet("/invoices/{id:guid}/qr.png", async (Guid id, BillingService s) =>
            await s.PaymentQrAsync(id) is { } qr ? Results.File(QrPng(qr.Payload), "image/png") : Results.NotFound());
        g.MapPost("/invoices/{id:guid}/report-transfer", async (Guid id, ReportTransferRequest r, BillingService s) =>
            new { id = await s.ReportTransferAsync(id, r.Amount, r.Reference, r.Note), message = T("Đã gửi BQL. Hoá đơn sẽ cập nhật khi kế toán xác nhận.") });

        // ---------------- Phản ánh ----------------
        g.MapGet("/catalog/{category}", (CatalogCategory category, CatalogService c) => c.ItemsAsync(category, activeOnly: true));
        g.MapGet("/apartments/{aid:guid}/tickets", (Guid aid, TicketService s) => s.MyTicketsAsync(aid));
        g.MapPost("/tickets", async (NewTicketRequest r, TicketService s) =>
            new { id = await s.CreateAsync(new NewTicket(r.ApartmentId, r.CategoryId, r.Title, r.Description, r.Location, r.Priority, TicketChannel.App, null, null)) });
        g.MapGet("/tickets/{id:guid}", async (Guid id, TicketService s, AttachmentService a) =>
        {
            var d = await s.GetAsync(id);
            var t = d.Ticket;
            return new
            {
                t.Id, t.Code, t.Title, t.Description, t.Location, priority = t.Priority, status = t.Status, statusName = TicketService.StatusName(t.Status),
                t.CreatedAt, t.DueAt, t.ResolvedAt, t.Resolution, t.Rating, t.RatingComment, d.ApartmentCode, d.CategoryName, handler = d.AssigneeName,
                comments = d.Comments, attachments = await a.ListAsync(TicketService.OwnerType, id)
            };
        });
        g.MapPost("/tickets/{id:guid}/comments", async (Guid id, CommentRequest r, TicketService s) => { await s.AddCommentAsync(id, r.Content, false); return Results.NoContent(); });
        g.MapPost("/tickets/{id:guid}/rate", async (Guid id, RateRequest r, TicketService s) => { await s.RateAsync(id, r.Rating, r.Comment); return Results.NoContent(); });
        g.MapPost("/tickets/{id:guid}/photos", async (Guid id, IFormFile file, AttachmentService a) =>
        {
            if (!(file.ContentType ?? "").StartsWith("image/")) throw new ValidationException("Chỉ gửi ảnh.");
            await using var st = file.OpenReadStream();
            return new { id = await a.UploadAsync(TicketService.OwnerType, id, st, file.FileName, file.ContentType, file.Length, "photo") };
        }).DisableAntiforgery();

        // ---------------- Tiện ích ----------------
        g.MapGet("/apartments/{aid:guid}/amenities", (Guid aid, AmenityService s) => s.ListAsync(aid));
        g.MapGet("/amenities/{id:guid}/slots", (Guid id, Guid apartmentId, DateOnly date, AmenityService s) => s.SlotsAsync(id, date, apartmentId));
        g.MapGet("/apartments/{aid:guid}/bookings", (Guid aid, AmenityService s) => s.MyBookingsAsync(aid));
        g.MapPost("/bookings", async (BookingRequest r, AmenityService s) =>
            new { id = await s.BookAsync(new NewBooking(r.AmenityId, r.ApartmentId, r.Date, r.Start, r.Slots, r.Guests, r.Note)) });
        g.MapPost("/bookings/{id:guid}/cancel", async (Guid id, AmenityService s) => { await s.CancelAsync(id, "Cư dân huỷ"); return Results.NoContent(); });

        // ---------------- Thông báo BQL ----------------
        g.MapGet("/apartments/{aid:guid}/notices", (Guid aid, NoticeService s) => s.ForResidentAsync(aid));
        g.MapPost("/apartments/{aid:guid}/notices/{id:guid}/read", async (Guid aid, Guid id, ReadNoticeRequest r, NoticeService s) =>
        {
            await s.MarkReadAsync(aid, id, r.Acknowledge);
            return Results.NoContent();
        });

        // ---------------- Khách & bưu phẩm ----------------
        g.MapGet("/apartments/{aid:guid}/visits", (Guid aid, SecurityService s) => s.MyVisitsAsync(aid));
        g.MapPost("/visits", (VisitRequest r, SecurityService s) =>
            s.RegisterAsync(new NewVisit(r.ApartmentId, r.VisitorName, r.Phone, r.GroupSize, r.VehiclePlate, r.PurposeId, r.Note, r.VisitDate, r.ValidUntil, null)));
        g.MapPost("/visits/{id:guid}/cancel", async (Guid id, SecurityService s) => { await s.CancelVisitAsync(id); return Results.NoContent(); });
        g.MapGet("/apartments/{aid:guid}/parcels", (Guid aid, SecurityService s) => s.MyParcelsAsync(aid));

        // ---------------- Chuông thông báo ----------------
        g.MapGet("/notifications", (MyNotifications n, bool? unreadOnly, int? page) => n.ListAsync(unreadOnly == true, page ?? 1));
        g.MapGet("/notifications/unread-count", async (MyNotifications n) => new { count = await n.UnreadCountAsync() });
        g.MapPost("/notifications/{id:guid}/read", async (Guid id, MyNotifications n) => { await n.MarkReadAsync(id); return Results.NoContent(); });
        g.MapPost("/notifications/read-all", async (MyNotifications n) => { await n.MarkReadAsync(null); return Results.NoContent(); });

        // ---------------- Thông báo đẩy (Firebase) ----------------
        // App gửi mã thiết bị khi đăng nhập / mở app / đổi ngôn ngữ (ngôn ngữ lấy từ Accept-Language); đăng xuất thì huỷ.
        g.MapGet("/devices/status", (IPushSender push) => new { enabled = push.IsConfigured });
        g.MapPost("/devices", async (DeviceRequest r, DeviceService s) =>
        {
            await s.RegisterAsync(r.Token, r.Platform, Localization.L10n.Lang);
            return Results.NoContent();
        });
        g.MapPost("/devices/unregister", async (DeviceRequest r, DeviceService s) => { await s.UnregisterAsync(r.Token); return Results.NoContent(); });

        // Mã QR từ chuỗi bất kỳ (mã khách cho bảo vệ quét) — không chứa dữ liệu nhạy cảm
        g.MapGet("/qr.png", (string text) =>
            string.IsNullOrWhiteSpace(text) || text.Length > 200 ? Results.BadRequest() : Results.File(QrPng(text), "image/png"));
    }

    public static byte[] QrPng(string text, int pixelsPerModule = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    public static string QrDataUri(string text) => "data:image/png;base64," + Convert.ToBase64String(QrPng(text, 8));
}
