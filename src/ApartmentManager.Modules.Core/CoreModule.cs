using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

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
        s.AddScoped<AttachmentService>();
        s.AddScoped<AuditQueryService>();
        s.AddScoped<ProjectService>();
        s.AddScoped<PreferenceService>();
        return s;
    }
}

