using soft.square.net.WebApi.Modules.Widgets.UseCases.Overrides;

namespace soft.square.net.WebApi.Modules.Widgets.Web.Overrides;

/// <summary>GET /posts/{post}/overrides: what is switched off on a post (version 0 = nothing).</summary>
public sealed class Get : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapGet("/{postPublicId}/overrides", async (string postPublicId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPostOverrideQuery(postPublicId), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Place, WidgetsPermissions.Read)
            .WithName("Widgets_GetPostOverrides")
            .WithSummary("The areas and widgets switched off on one post (version 0 when nothing is).");
}

/// <summary>PUT /posts/{post}/overrides: save the post's choices; <c>version</c> is the version the editor read.</summary>
public sealed class Save : IEndpoint
{
    /// <summary>The request body: the version read (0 when there was none) and what to switch off.</summary>
    public sealed record OverrideSave(int Version, IReadOnlyList<string>? HideAreas, IReadOnlyList<string>? HideWidgets);

    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapPut("/{postPublicId}/overrides", async (string postPublicId, OverrideSave save, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SavePostOverrideCommand(postPublicId, save.Version, save.HideAreas, save.HideWidgets), ct)).ToOkResult())
            .RequirePermission(WidgetsPermissions.Place)
            .WithName("Widgets_SavePostOverrides")
            .WithSummary("Save what is switched off on a post (400 when invalid, 409 when someone saved since). Nothing hidden removes it.");
}

/// <summary>DELETE /posts/{post}/overrides: switch everything back on for the post (safe to repeat).</summary>
public sealed class Delete : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapDelete("/{postPublicId}/overrides", async (string postPublicId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeletePostOverrideCommand(postPublicId), ct)).ToNoContentResult())
            .RequirePermission(WidgetsPermissions.Place)
            .WithName("Widgets_DeletePostOverrides")
            .WithSummary("Remove the post's overrides.");
}
