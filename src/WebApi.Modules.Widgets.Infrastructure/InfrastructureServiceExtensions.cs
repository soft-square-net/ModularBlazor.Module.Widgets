using System.Net;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data;
using soft.square.net.WebApi.Modules.Widgets.Infrastructure.Http;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Public;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext (and through it the repositories of
    /// every aggregate root), the settings history, the integration outbox (<c>widgets.changed.v1</c>), and the widget source,
    /// which reads Content and Module.Seo through the gateway on the module's one HttpClient (no redirects, no cookies).
    /// The connection comes from the tenant, so there is no connection string here.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<WidgetsDbContext>();
        services.AddIntegrationEvents<WidgetsDbContext>(o => o.Source = "widgets");
        services.AddScoped<IWidgetsHistory, WidgetsHistory>();

        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        }) { Timeout = TimeSpan.FromSeconds(100), MaxResponseContentBufferSize = 4 * 1024 * 1024 });
        services.AddScoped<IWidgetSource, HttpWidgetSource>();
        return services;
    }
}
