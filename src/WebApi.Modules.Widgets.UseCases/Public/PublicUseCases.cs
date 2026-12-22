using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Overrides;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Public;

/// <summary>One widget of a public page: its id and type, and its finished HTML fragment.</summary>
public sealed record PublicWidget(string Id, string Type, string Html);

/// <summary>The widgets of a public page: the settings version and, for each area of the page kind that has one, its widgets.</summary>
public sealed record PublicPage(int Version, IReadOnlyDictionary<string, IReadOnlyList<PublicWidget>> Areas);

/// <summary>
/// The widgets of a public page (anonymous). <paramref name="Kind"/> is home, section, tag or post; <paramref name="Post"/>
/// the post's public id (post pages); <paramref name="Section"/> its (or the page's) section term; <paramref name="Language"/>
/// the page's language. Not found: no widgets on this page (the detail starts with <see cref="PublicHandlers.NoWidgetsPrefix"/>).
/// </summary>
public sealed record GetPublicPageQuery(string? Kind, string? Post, string? Section, string? Language) : IQuery<Result<PublicPage>>;

public sealed class PublicHandlers(WidgetsSettingsReader reader, IWidgetSource source, IReadRepository<PostOverride> overrides) : IQueryHandler<GetPublicPageQuery, Result<PublicPage>>
{
    public const string NoWidgetsPrefix = "No widgets: ";

    public async ValueTask<Result<PublicPage>> Handle(GetPublicPageQuery query, CancellationToken ct)
    {
        var kind = query.Kind?.Trim().ToLowerInvariant();
        if (!WidgetAreas.IsKnownKind(kind))
            return Result<PublicPage>.Invalid(new ValidationError($"The page kind is one of: {string.Join(", ", WidgetAreas.Kinds)}."));
        var language = query.Language?.Trim();
        if (!WidgetSettings.IsLanguage(language))
            return Result<PublicPage>.Invalid(new ValidationError("Send the page's language (lang), like ar or en."));
        var post = Clean(query.Post);
        var section = Clean(query.Section);

        var current = await reader.CurrentAsync(ct);
        var hidden = kind == WidgetAreas.KindPost ? await HiddenOnPostAsync(post, ct) : PostChoices.None;
        var wanted = new List<(string Area, Widget Widget)>();
        foreach (var area in WidgetAreas.ForKind(kind!))
            if (!hidden.HideAreas.Contains(area) && current.Areas.TryGetValue(area, out var widgets))
                wanted.AddRange((widgets ?? []).Where(w => w is { Enabled: true } && WidgetTypes.IsKnown(w.Type) && !hidden.HideWidgets.Contains(w.Id)).Select(w => (area, w)));
        if (wanted.Count == 0) return Result<PublicPage>.NotFound(NoWidgetsPrefix + "nothing is configured for this page.");

        // The widgets fill in at the same time; one that fails is left out, the others stay.
        var rendered = await Task.WhenAll(wanted.Select(w => RenderAsync(w.Widget, language!, post, section, ct)));
        var areas = new Dictionary<string, IReadOnlyList<PublicWidget>>();
        foreach (var area in WidgetAreas.ForKind(kind!))
        {
            var shown = wanted.Select((w, i) => (w, html: rendered[i])).Where(x => x.w.Area == area && x.html is not null)
                .Select(x => new PublicWidget(x.w.Widget.Id, x.w.Widget.Type, x.html!)).ToList();
            if (shown.Count > 0) areas[area] = shown;
        }
        return areas.Count == 0
            ? Result<PublicPage>.NotFound(NoWidgetsPrefix + "no widget has anything to show on this page.")
            : new PublicPage(current.Version, areas);
    }

    /// <summary>What the post switches off. A failing read shows the widgets (a post's choice never breaks the page).</summary>
    private async Task<PostChoices> HiddenOnPostAsync(string? post, CancellationToken ct)
    {
        if (PostIds.Clean(post) is not { } id) return PostChoices.None;
        try
        {
            return await overrides.FirstOrDefaultAsync(new PostOverrideSpec(id, tracked: false), ct) is { } row ? row.Read() : PostChoices.None;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return PostChoices.None; }
    }

    private async Task<string?> RenderAsync(Widget widget, string language, string? post, string? section, CancellationToken ct)
    {
        try
        {
            var limit = widget.Options?.Limit is { } l ? Math.Clamp(l, WidgetSettings.MinLimit, WidgetSettings.MaxLimit) : WidgetSettings.DefaultLimit;
            switch (widget.Type)
            {
                case WidgetTypes.Text:
                    return WidgetHtml.Text(widget, language);
                case WidgetTypes.Latest:
                case WidgetTypes.Section:
                {
                    var links = await source.LatestAsync(language, Clean(widget.Options?.TermId), limit, post, ct);
                    return links is null ? null : WidgetHtml.Links(widget, language, links);
                }
                case WidgetTypes.Slider:
                {
                    var slides = await source.LatestSlidesAsync(language, Clean(widget.Options?.TermId), limit, post, ct);
                    return slides is null ? null : WidgetHtml.Slider(widget, language, slides);
                }
                case WidgetTypes.Standings:
                case WidgetTypes.NextMatches:
                {
                    if (widget.Options?.TournamentId is not { } tournament) return null;
                    var kind = widget.Type == WidgetTypes.Standings ? "standings" : "next";
                    return WidgetHtml.Tournament(widget, language, await source.TournamentAsync(kind, language, tournament, widget.Options.TeamId, limit, ct));
                }
                case WidgetTypes.FeaturedProperties:
                case WidgetTypes.LatestProperties:
                {
                    var o = widget.Options;
                    var folder = o?.Base ?? $"/{language}/properties";
                    var kind = widget.Type == WidgetTypes.FeaturedProperties ? "featured" : "latest";
                    return WidgetHtml.Fragment(widget, language, await source.PropertiesAsync(kind, language, folder, o?.Purpose, o?.City, o?.PropertyType, Math.Min(limit, 12), ct));
                }
                case WidgetTypes.Related:
                {
                    var links = await source.RelatedAsync(language, post, section, limit, ct);
                    return links is null ? null : WidgetHtml.Links(widget, language, links);
                }
                default:
                    return null;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return null; } // a widget never fails the page
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
