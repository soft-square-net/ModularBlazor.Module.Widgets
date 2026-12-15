using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Modules.Widgets.Infrastructure;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Web.Configurations;

public static class ServiceConfigs
{
    /// <summary>
    /// Everything the module registers, in the module's own container (never the host's): settings, data access, any
    /// services the use cases share, and the mediator with every handler.
    /// </summary>
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<WidgetsOptions>(settings.GetSection("Widgets"));
        services.AddInfrastructureServices();

        services.AddScoped<WidgetsSettingsReader>(); // shared by the settings and the public page

        services.AddMediatorSourceGen();
        return services;
    }
}
