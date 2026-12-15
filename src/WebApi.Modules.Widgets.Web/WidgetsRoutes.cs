using Carter;
using Overrides = soft.square.net.WebApi.Modules.Widgets.Web.Overrides;
using Public = soft.square.net.WebApi.Modules.Widgets.Web.Public;
using Settings = soft.square.net.WebApi.Modules.Widgets.Web.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Web;

/// <summary>
/// The module's route table, and its only Carter module (the runtime maps the Carter modules of the entry assembly,
/// under <c>/api/widgets</c>). Every endpoint is listed here once, in the order of the OpenAPI document. A new
/// endpoint: add its file under the resource folder, then one line here.
/// </summary>
public sealed class WidgetsRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        var settings = app.MapGroup("/settings").WithTags("Settings").AddEndpointFilter<WidgetsProblemsFilter>();
        Settings.Get.Map(settings);
        Settings.Save.Map(settings);
        Settings.ListHistory.Map(settings);
        Settings.GetVersion.Map(settings);
        Settings.Restore.Map(settings);

        // What is switched off on one post (permission widgets.place).
        var posts = app.MapGroup("/posts").WithTags("Posts").AddEndpointFilter<WidgetsProblemsFilter>();
        Overrides.Get.Map(posts);
        Overrides.Save.Map(posts);
        Overrides.Delete.Map(posts);

        // The anonymous answer Module.Site reads (the tenant from the host name or X-Tenant).
        var pub = app.MapGroup("/public").WithTags("Public").AddEndpointFilter<WidgetsProblemsFilter>();
        Public.GetPage.Map(pub);
    }
}
