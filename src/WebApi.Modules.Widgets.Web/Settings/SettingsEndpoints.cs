using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Web.Settings;

/// <summary>GET /settings: the current settings (version 0 = the starter, not saved yet).</summary>
public sealed class Get : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapGet("/", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetWidgetsSettingsQuery(), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Read)
            .WithName("Widgets_GetSettings")
            .WithSummary("The tenant's widgets: each area's ordered widgets (version 0 is the starter).");
}

/// <summary>PUT /settings: save the areas as the next version; <c>version</c> is the version the editor opened.</summary>
public sealed class Save : IEndpoint
{
    /// <summary>The request body: the version the editor opened, the whole areas, and an optional note for the history.</summary>
    public sealed record SettingsSave(int Version, IReadOnlyDictionary<string, IReadOnlyList<Widget>>? Areas, string? Comment = null);

    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapPut("/", async (SettingsSave save, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SaveWidgetsSettingsCommand(save.Version, new WidgetSettings { Areas = save.Areas ?? new Dictionary<string, IReadOnlyList<Widget>>() }, save.Comment), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Manage)
            .WithName("Widgets_SaveSettings")
            .WithSummary("Save the widgets as a new version (400 when invalid, 409 when someone saved since).");
}

/// <summary>GET /settings/history: the change history, newest first.</summary>
public sealed class ListHistory : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapGet("/history", async (ISender sender, CancellationToken ct, int page = 1, int pageSize = 20) =>
                (await sender.Send(new ListWidgetsHistoryQuery(page, pageSize), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Manage)
            .WithName("Widgets_ListSettingsHistory")
            .WithSummary("Who changed the widgets, and when.");
}

/// <summary>GET /settings/history/{version}: one saved version.</summary>
public sealed class GetVersion : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapGet("/history/{version:int}", async (int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWidgetsVersionQuery(version), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Manage)
            .WithName("Widgets_GetSettingsVersion")
            .WithSummary("One saved version of the widgets.");
}

/// <summary>POST /settings/restore/{version}: save an earlier version again, as the newest.</summary>
public sealed class Restore : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapPost("/restore/{version:int}", async (int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RestoreWidgetsVersionCommand(version), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Manage)
            .WithName("Widgets_RestoreSettings")
            .WithSummary("Restore an earlier version: it is saved again as the newest, so the history only grows.");
}
