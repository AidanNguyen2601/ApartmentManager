using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ApartmentManager.Modules.Core;

public static class CoreModule
{
    public static IServiceCollection AddCoreModule(this IServiceCollection s)
    {
        s.AddScoped<AuthService>();
        s.AddScoped<UserAdminService>();
        s.AddScoped<RoleService>();
        s.AddScoped<CatalogService>();
        s.AddScoped<IDirectory, DirectoryService>();
        s.AddScoped<INotificationService, NotificationService>();
        s.AddScoped<MyNotifications>();
        s.AddSingleton<PushQueue>();
        s.AddScoped<PushDelivery>();
        s.AddScoped<DeviceService>();
        s.TryAddSingleton<IPushSender, NoPushSender>();   // tầng Web thay bằng Firebase khi đã cấu hình
        s.AddScoped<AttachmentService>();
        s.AddScoped<AuditQueryService>();
        s.AddScoped<ProjectService>();
        s.AddScoped<PreferenceService>();
        return s;
    }
}

