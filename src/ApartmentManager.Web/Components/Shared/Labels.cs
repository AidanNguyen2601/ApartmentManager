using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Operations;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using MudBlazor;

namespace ApartmentManager.Web.Components.Shared;

/// <summary>Tên hiển thị và màu trạng thái cho các phân hệ.</summary>
public static class L
{
    public static (string, Color) Of(ApartmentStatus s) => (ProjectService.StatusName(s), s switch
    {
        ApartmentStatus.Vacant => Color.Default, ApartmentStatus.Occupied => Color.Success, ApartmentStatus.Rented => Color.Info, _ => Color.Warning
    });

    public static (string, Color) Of(InvoiceStatus s) => (BillingService.StatusName(s), s switch
    {
        InvoiceStatus.Unpaid => Color.Warning, InvoiceStatus.Partial => Color.Info, InvoiceStatus.Paid => Color.Success, _ => Color.Default
    });

    public static (string, Color) Of(PeriodStatus s) => (BillingService.PeriodStatusName(s), s switch
    {
        PeriodStatus.Draft => Color.Default, PeriodStatus.Issued => Color.Info, _ => Color.Success
    });

    public static (string, Color) Of(PaymentStatus s) => (BillingService.PaymentStatusName(s), s switch
    {
        PaymentStatus.PendingConfirm => Color.Warning, PaymentStatus.Confirmed => Color.Success, _ => Color.Error
    });

    public static (string, Color) Of(TicketStatus s) => (TicketService.StatusName(s), s switch
    {
        TicketStatus.New => Color.Warning, TicketStatus.Assigned => Color.Info, TicketStatus.InProgress => Color.Primary,
        TicketStatus.Resolved => Color.Secondary, TicketStatus.Closed => Color.Success, _ => Color.Default
    });

    public static (string, Color) Of(TicketPriority p) => (TicketService.PriorityName(p), p switch
    {
        TicketPriority.Low => Color.Default, TicketPriority.Normal => Color.Info, TicketPriority.High => Color.Warning, _ => Color.Error
    });

    public static (string, Color) Of(BookingStatus s) => (AmenityService.StatusName(s), s switch
    {
        BookingStatus.Pending => Color.Warning, BookingStatus.Approved => Color.Success, BookingStatus.Rejected => Color.Error, _ => Color.Default
    });

    public static (string, Color) Of(NoticeStatus s) => s switch
    {
        NoticeStatus.Draft => ("Nháp", Color.Default), NoticeStatus.Published => ("Đã đăng", Color.Success), _ => ("Lưu trữ", Color.Dark)
    };

    public static (string, Color) Of(VisitStatus s) => (SecurityService.VisitStatusName(s), s switch
    {
        VisitStatus.Registered => Color.Info, VisitStatus.CheckedIn => Color.Warning, VisitStatus.CheckedOut => Color.Success, VisitStatus.Cancelled => Color.Default, _ => Color.Error
    });

    public static (string, Color) Of(ParcelStatus s) => (SecurityService.ParcelStatusName(s), s switch
    {
        ParcelStatus.Received => Color.Warning, ParcelStatus.PickedUp => Color.Success, _ => Color.Default
    });

    public static (string, Color) Of(AssetStatus s) => (OperationsService.StatusName(s), s switch
    {
        AssetStatus.Operating => Color.Success, AssetStatus.UnderMaintenance => Color.Warning, AssetStatus.Broken => Color.Error, _ => Color.Default
    });

    public static (string, Color) Of(VehicleStatus s) => s switch
    {
        VehicleStatus.Active => ("Đang gửi", Color.Success), VehicleStatus.Suspended => ("Tạm ngưng", Color.Warning), _ => ("Đã huỷ", Color.Default)
    };

    public static string Period(int p) => SharedKernel.Period.Text(p);
}
