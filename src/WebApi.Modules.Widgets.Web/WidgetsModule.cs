using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Modules.Widgets.Web.Configurations;

namespace soft.square.net.WebApi.Modules.Widgets.Web;

/// <summary>
/// The module: its manifest (id, name, version, route prefix, default settings, permissions) and its services.
/// This is the composition root (the Ardalis template's Program.cs): the runtime creates it, reads the manifest and
/// calls <see cref="ConfigureServices"/> on the module's own container; the endpoints are in
/// <see cref="WidgetsRoutes"/>, mapped under <c>/api/widgets</c>. Tenant data, schema "widgets". Publishes <c>widgets.changed.v1</c> when the settings are saved.
/// </summary>
public sealed class WidgetsModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("widgets", "Widgets", "0.1.0", "widgets")
    {
        Description = "Widgets of the public site: a tenant-managed sidebar, home widgets and related posts. Versioned settings with history, and the finished HTML fragments Module.Site puts in its pages.",
        // ApiBaseUrl is the gateway's address (like Site:ApiBaseUrl): the public page reads Content's lists and Seo's related posts through it.
        DefaultSettings = new Dictionary<string, string?>
        {
            ["Widgets:MaxPageSize"] = "100",
            ["Widgets:ApiBaseUrl"] = "",
            ["Widgets:RequestTimeoutSeconds"] = "5"
        },
        Permissions = WidgetsPermissions.All
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
