using soft.square.net.WebApi.Modules.Widgets.UseCases.Public;

namespace soft.square.net.WebApi.Modules.Widgets.Web.Public;

/// <summary>
/// GET /public/page?kind=&amp;post=&amp;section=&amp;lang=: the widgets of a public page (anonymous; tenant from the host
/// or <c>X-Tenant</c>): for each area of the page kind that has widgets, their finished HTML fragments. 404 problem
/// "No widgets: …" when the page has none. Never cached (<c>no-store</c>): Module.Site caches by the settings stamp.
/// </summary>
public sealed class GetPage : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder group) =>
        group.MapGet("/page", async (HttpContext http, ISender sender, CancellationToken ct, string? kind = null, string? post = null, string? section = null, string? lang = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicPageQuery(kind, post, section, lang), ct)).ToOkResult();
            })
            .AllowAnonymous()
            .WithName("Widgets_GetPublicPage")
            .WithSummary("The widgets of a public page, as finished HTML fragments per area.");
}
