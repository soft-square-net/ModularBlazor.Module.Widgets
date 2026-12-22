using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.UseCases;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Public;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Http;

/// <summary>
/// <see cref="IWidgetSource"/> over Content's anonymous <c>/api/content/public/lists/{language}[/terms/{id}]</c> and
/// Module.Seo's <c>/api/seo/related</c>, through the gateway (<c>Widgets:ApiBaseUrl</c>) with the tenant in
/// <c>X-Tenant</c> (scoped, on the module's one HttpClient). It never throws for a source: a missing base address, a
/// refusal, a timeout or an answer it does not understand is null, and the widget is left out.
/// </summary>
public sealed class HttpWidgetSource(HttpClient http, ITenantContext tenant, IOptions<WidgetsOptions> options) : IWidgetSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record ImageWire(string? Url, string? Alt);

    private sealed record ListItemWire(string? PublicId, string? Title, string? Path, string? Summary = null, ImageWire? LeadImage = null);

    private sealed record ListWire(List<ListItemWire>? Items);

    private sealed record FragmentWire(string? Html);

    private sealed record RelatedWire(string? PublicId, string? Title, string? Url);

    public async Task<IReadOnlyList<WidgetLink>?> LatestAsync(string language, string? termId, int limit, string? exceptPost, CancellationToken ct) =>
        await NewestAsync(language, termId, limit, exceptPost, ct) is { } items ? [.. items.Select(i => new WidgetLink(i.Title!, i.Path!))] : null;

    public async Task<IReadOnlyList<WidgetSlide>?> LatestSlidesAsync(string language, string? termId, int limit, string? exceptPost, CancellationToken ct) =>
        await NewestAsync(language, termId, limit, exceptPost, ct) is { } items
            ? [.. items.Select(i => new WidgetSlide(i.Title!, i.Path!, i.Summary, i.LeadImage?.Url, i.LeadImage?.Alt))]
            : null;

    private async Task<List<ListItemWire>?> NewestAsync(string language, string? termId, int limit, string? exceptPost, CancellationToken ct)
    {
        var url = $"api/content/public/lists/{Uri.EscapeDataString(language)}" + (termId is null ? "" : "/terms/" + Uri.EscapeDataString(termId))
                  + $"?page=1&pageSize={(limit + (exceptPost is null ? 0 : 1)).ToString(CultureInfo.InvariantCulture)}";
        if (await GetAsync<ListWire>(url, ct) is not { } list) return null;
        return [.. (list.Items ?? [])
            .Where(i => i.Title is { Length: > 0 } && WidgetHtml.IsSafeHref(i.Path) && !Same(i.PublicId, exceptPost))
            .Take(limit)];
    }

    public async Task<IReadOnlyList<WidgetLink>?> RelatedAsync(string language, string? post, string? section, int limit, CancellationToken ct)
    {
        if (post is not null)
        {
            var query = $"api/seo/related?post={Uri.EscapeDataString(post)}&limit={limit.ToString(CultureInfo.InvariantCulture)}&culture={Uri.EscapeDataString(language)}"
                        + (section is null ? "" : "&section=" + Uri.EscapeDataString(section));
            if (await GetAsync<List<RelatedWire>>(query, ct) is { } related)
            {
                var links = related.Where(r => r.Title is { Length: > 0 } && !Same(r.PublicId, post))
                    .Select(r => (r.Title!, Href: SitePath(r.Url, language))).Where(r => WidgetHtml.IsSafeHref(r.Href))
                    .Take(limit).Select(r => new WidgetLink(r.Item1, r.Href!)).ToList();
                if (links.Count > 0) return links;
            }
        }
        // Seo is not there, or has nothing: the newest posts of the post's section, else of all. The section is whatever the page
        // names (the post's category as Content stores it), which Content may not know as a section term (404), or the post may
        // be alone in it: either way the newest of all beat no list at all.
        var newest = await LatestAsync(language, section, limit, post, ct);
        return newest is { Count: > 0 } || section is null ? newest : await LatestAsync(language, null, limit, post, ct);
    }

    public async Task<string?> TournamentAsync(string kind, string language, int tournamentId, int? teamId, int limit, CancellationToken ct) =>
        await GetAsync<FragmentWire>($"api/tournament/public/tournaments/{tournamentId.ToString(CultureInfo.InvariantCulture)}/widgets/{Uri.EscapeDataString(kind)}"
            + $"?lang={Uri.EscapeDataString(language)}&limit={limit.ToString(CultureInfo.InvariantCulture)}"
            + (teamId is { } team ? "&team=" + team.ToString(CultureInfo.InvariantCulture) : ""), ct) is { Html: { Length: > 0 } html } ? html : null;

    public async Task<string?> PropertiesAsync(string kind, string language, string folder, string? purpose, string? city, string? propertyType, int limit, CancellationToken ct) =>
        await GetAsync<FragmentWire>($"api/realestate/public/widgets/{Uri.EscapeDataString(kind)}"
            + $"?lang={Uri.EscapeDataString(language)}&base={Uri.EscapeDataString(folder)}&limit={limit.ToString(CultureInfo.InvariantCulture)}"
            + (purpose is null ? "" : "&purpose=" + Uri.EscapeDataString(purpose))
            + (city is null ? "" : "&city=" + Uri.EscapeDataString(city))
            + (propertyType is null ? "" : "&propertyType=" + Uri.EscapeDataString(propertyType)), ct) is { Html: { Length: > 0 } html } ? html : null;

    /// <summary>
    /// Seo gives a post's address as Content serves it, without the site's language folder: <c>/ar/…</c> is added unless it
    /// is already there. An https address stays as it is.
    /// </summary>
    public static string? SitePath(string? url, string language)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!url.StartsWith('/')) return url;
        var folder = "/" + language.ToLowerInvariant();
        return url.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase) || url.Equals(folder, StringComparison.OrdinalIgnoreCase)
            ? url
            : folder + url;
    }

    private static bool Same(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The JSON answer of a 200; null for anything else (and for a base address that is not set).</summary>
    private async Task<T?> GetAsync<T>(string url, CancellationToken ct) where T : class
    {
        var settings = options.Value;
        if (!Uri.TryCreate(settings.ApiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUrl) || baseUrl.Scheme is not ("http" or "https"))
            return null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUrl, url));
            request.Headers.Add(TenancyNames.Header, tenant.Required.Id);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.RequestTimeoutSeconds, 1, 60)));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK) return null;
            return await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }
}
