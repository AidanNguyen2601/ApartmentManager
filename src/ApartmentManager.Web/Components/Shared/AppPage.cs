using ApartmentManager.SharedKernel;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace ApartmentManager.Web.Components.Shared;

/// <summary>Lớp cơ sở cho các trang: báo lỗi nghiệp vụ bằng snackbar, hộp xác nhận, kiểm tra quyền.</summary>
public abstract class AppPage : ComponentBase
{
    [Inject] protected ISnackbar Snackbar { get; set; } = default!;
    [Inject] protected IDialogService Dialogs { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;
    [Inject] protected ICurrentUser Me { get; set; } = default!;
    [Inject] protected UiState Ui { get; set; } = default!;
    [Inject] private ILogger<AppPage> Log { get; set; } = default!;

    protected bool Busy { get; set; }
    protected bool Denied { get; set; }

    protected bool Can(string permission) => Me.HasPermission(permission);

    /// <summary>Chạy thao tác; lỗi nghiệp vụ hiện thông báo vàng, lỗi hệ thống hiện thông báo đỏ.</summary>
    protected async Task<bool> Run(Func<Task> action, string? success = null)
    {
        Busy = true;
        try
        {
            await action();
            if (success is not null) Snackbar.Add(T(success), Severity.Success);
            return true;
        }
        catch (NotFoundException ex) { Snackbar.Add(T(ex.Message), Severity.Warning); }
        catch (ForbiddenException ex) { Snackbar.Add(T(ex.Message), Severity.Error); }
        catch (AppException ex) { Snackbar.Add(T(ex.Message), Severity.Warning); }
        catch (Exception ex)
        {
            Log.LogError(ex, "Lỗi giao diện");
            Snackbar.Add(T("Có lỗi hệ thống. Vui lòng thử lại hoặc báo quản trị."), Severity.Error);
        }
        finally
        {
            Busy = false;
            StateHasChanged();
        }
        return false;
    }

    protected async Task<T?> Load<T>(Func<Task<T>> action)
    {
        T? result = default;
        await Run(async () => result = await action());
        return result;
    }

    protected async Task<bool> Confirm(string message, string yes = "Đồng ý") =>
        await Dialogs.ShowMessageBoxAsync(T("Xác nhận"), T(message), yesText: T(yes), cancelText: T("Huỷ")) == true;

    /// <summary>Hộp nhập một dòng (lý do từ chối, lý do huỷ...). Trả về null nếu huỷ.</summary>
    protected async Task<string?> Prompt(string title, string label, bool required = true)
    {
        var p = new DialogParameters<PromptDialog> { { x => x.Label, T(label) }, { x => x.Required, required } };
        var dlg = await Dialogs.ShowAsync<PromptDialog>(T(title), p, new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true });
        var r = await dlg.Result;
        return r is { Canceled: false, Data: string s } ? s : null;
    }

    protected void Download(Guid attachmentId) => Nav.NavigateTo($"/files/{attachmentId}", forceLoad: true);
}

/// <summary>Trạng thái giao diện trong một phiên (đếm thông báo chưa đọc để thanh trên cùng cập nhật).</summary>
public sealed class UiState
{
    public event Action? Changed;
    public void NotifyChanged() => Changed?.Invoke();
}

public static class Fmt
{
    private static readonly TimeSpan Vn = TimeSpan.FromHours(7);

    public static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Vn);
    public static DateTime ToUtc(DateTime local) => DateTime.SpecifyKind(local - Vn, DateTimeKind.Utc);
    public static DateTime NowLocal => DateTime.UtcNow.Add(Vn);
    public static DateOnly Today => DateOnly.FromDateTime(NowLocal);

    public static string DT(DateTime? utc) => utc is { } d ? Local(d).ToString("HH:mm dd/MM/yyyy") : "";
    public static string D(DateTime? utc) => utc is { } d ? Local(d).ToString("dd/MM/yyyy") : "";
    public static string T(DateTime utc) => Local(utc).ToString("HH:mm");
    public static string T2(DateTime? utc) => utc is { } d ? Local(d).ToString("HH:mm dd/MM") : "";
    public static string D(DateOnly? d) => d?.ToString("dd/MM/yyyy") ?? "";
    public static string Money(decimal v, string currency = "VND") => currency == "VND" ? $"{v:N0} đ" : $"{v:N2} {currency}";
    public static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB"
    };

    public static DateTime? ToPicker(DateOnly? d) => d?.ToDateTime(TimeOnly.MinValue);
    public static DateOnly? FromPicker(DateTime? d) => d is { } x ? DateOnly.FromDateTime(x) : null;

    public static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        return span.TotalMinutes < 1 ? Localization.L10n.T("vừa xong")
            : span.TotalHours < 1 ? Localization.L10n.T("{0} phút trước", (int)span.TotalMinutes)
            : span.TotalDays < 1 ? Localization.L10n.T("{0} giờ trước", (int)span.TotalHours)
            : span.TotalDays < 7 ? Localization.L10n.T("{0} ngày trước", (int)span.TotalDays)
            : D(utc);
    }

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "?" : parts[^1][..1].ToUpperInvariant();
    }
}
