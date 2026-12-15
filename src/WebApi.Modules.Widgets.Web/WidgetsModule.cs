using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Modules.Widgets.Web.Configurations;

namespace soft.square.net.WebApi.Modules.Widgets.Web;

/// <summary>
/// The module: its manifest (id, name, version, route prefix, default settings, permissions) and its services.
/// This is the composition root (the Ardalis template's Program.cs): the runtime creates it, reads the manifest and
/// calls <see cref="ConfigureServices"/> on the module's own container; the endpoints are in
/// <see cref="WidgetsRoutes"/>, mapped under <c>/api/widgets</c>. Tenant data, schema "widgets".
/// </summary>
public sealed class WidgetsModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("widgets", "Widgets", "0.1.0", "widgets")
    {
        Description = "Widgets: notes per tenant (the template's example; replace with the module's own features).",
        DefaultSettings = new Dictionary<string, string?> { ["Widgets:MaxPageSize"] = "100" },
        Permissions = WidgetsPermissions.All
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
